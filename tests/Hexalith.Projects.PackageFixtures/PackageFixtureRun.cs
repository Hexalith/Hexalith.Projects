namespace Hexalith.Projects.PackageFixtures;

using Microsoft.Extensions.DependencyInjection;

using Grpc.Net.Client;

using Grpc.Core;

using System.Security.Cryptography;

using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

using Aspire.Hosting;
using Aspire.Hosting.Testing;

/// <summary>Runs both real package-mode browser phases and always awaits AppHost and private-state teardown.</summary>
internal static class PackageFixtureRun
{
    internal static async Task RunAsync(string[] arguments, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        bool browserOnly = arguments.Length == 3 && arguments[2] == "--actual-owner-browser-only";
        if ((arguments.Length != 2 && !browserOnly) || arguments[0] != "--root")
            throw new ArgumentException("Expected --root <Projects repository root> [--actual-owner-browser-only].");
        string root = Path.GetFullPath(arguments[1]);
        if (!File.Exists(Path.Combine(root, "Hexalith.Projects.CI.slnx")))
            throw new InvalidOperationException("Package fixture repository root is missing.");
        string host = Path.Combine(root, "tests/Hexalith.Projects.PackageFixtures.AppHost/bin/Release/net11.0/Hexalith.Projects.PackageFixtures.AppHost.dll");
        if (!File.Exists(host)) throw new InvalidOperationException("Build the Release/package fixture AppHost before running its driver.");
        if (Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") is { } environment && environment != "Development")
            throw new InvalidOperationException("Package fixtures cannot activate outside their private Development context.");
        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Development");
        Environment.SetEnvironmentVariable("DOTNET_WATCH", "false");
        Type entryPoint = Assembly.LoadFrom(host).GetType("Program")
            ?? throw new InvalidOperationException("The prebuilt AppHost entry point is missing.");
        string workspace = Path.Combine(root, "tests/e2e");
        using (CancellationTokenSource staticCheck = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            staticCheck.CancelAfter(TimeSpan.FromMinutes(2));
            await FixtureProcess.RunAsync("node", [Path.Combine(workspace, "node_modules/typescript/bin/tsc"), "--noEmit"],
                workspace, staticCheck.Token, printOutput: true).ConfigureAwait(false);
        }
        List<string> nativeCompleted = [];
        if (browserOnly)
        {
            string resultFile = Environment.GetEnvironmentVariable("E2E_BROWSER_RESULT_FILE")
                ?? throw new InvalidOperationException("The selected browser phase requires a private result path.");
            if (!Path.IsPathFullyQualified(resultFile) || File.Exists(resultFile))
                throw new InvalidOperationException("The selected browser phase requires a new absolute result path.");
            string? failure = await RunPhaseAsync(root, entryPoint, true, "browser", nativeCompleted, cancellationToken, resultFile).ConfigureAwait(false);
            Console.WriteLine("[package-fixtures] phase-cleanup-verified=browser");
            if (failure is not null) throw new InvalidOperationException("Package fixture phase failed: " + failure);
            return;
        }
        IReadOnlyList<string> failedPhases = await PackagePhaseSequence.RunAsync(new[]
        {
            (true, "main"), (true, "duplicate"), (true, "full-replay"),
            (true, "tenant-access-recovery"), (false, "compatibility"), (true, "browser"),
        }, selected => RunPhaseAsync(root, entryPoint, selected.Item1, selected.Item2, nativeCompleted, cancellationToken),
            cancellationToken).ConfigureAwait(false);
        Console.WriteLine("[package-native] scenarios=4 passed=" + nativeCompleted.Count + " failed=" + (4 - nativeCompleted.Count) + " skipped=0");
        if (failedPhases.Count != 0)
            throw new InvalidOperationException("Package fixture phases failed: " + string.Join(",", failedPhases));
        if (!nativeCompleted.SequenceEqual(new[] { "main", "duplicate", "full-replay", "tenant-access-recovery" }))
            throw new InvalidOperationException("The required native product matrix did not execute completely.");
    }

    // A returned assertion category proves that every await-using scope has disposed.
    // Stop/disposal/removal exceptions escape this method and prohibit later allocation.
    private static async Task<string?> RunPhaseAsync(string root, Type entryPoint, bool actualOwners, string scenario,
        List<string> nativeCompleted, CancellationToken cancellationToken, string? browserResultFile = null)
    {
        string? failureCategory = null;
        string workspace = Path.Combine(root, "tests/e2e");

        Console.WriteLine("[package-fixtures] phase=" + scenario);
        FixtureScratch scratch = new(actualOwners);
        await using var scratchCleanup = scratch.ConfigureAwait(false);
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(45));
        FixtureInputs inputs = new(scratch, root, actualOwners, scenario);
        await using var inputCleanup = inputs.ConfigureAwait(false);
        await inputs.PrepareAsync(timeout.Token).ConfigureAwait(false);
        PackageApplicationFactory factory = new(entryPoint, ["--environment", "Development",
            "--Logging:LogLevel:Default=Warning", "--Projects:PackageFixtures:Enabled=true", "--Projects:PackageFixtures:ConfigurationFile=" + scratch.File("configuration.json")], scratch.Directory);
        await using var factoryCleanup = factory.ConfigureAwait(false);
        DistributedApplication? application = null;
        try
        {
            using (CancellationTokenSource startup = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token))
            {
                startup.CancelAfter(TimeSpan.FromMinutes(5));
                Console.WriteLine("[package-fixtures] phase-activation=" + scenario);
                await factory.StartAsync(startup.Token).ConfigureAwait(false);
                application = factory.Application ?? throw new InvalidOperationException("AppHost did not publish its built application.");
                string[] resources = actualOwners
                    ? ["eventstore", "tenants", "projects", "projects-workers", "projects-ui", "folders", "folders-workers", "browser-read-observer"]
                    : ["eventstore", "tenants", "projects", "projects-workers", "projects-ui", "conversations", "folders", "memories", "live-fixtures"];
                foreach (string resource in resources)
                    await application.ResourceNotifications.WaitForResourceHealthyAsync(resource, startup.Token).ConfigureAwait(false);
                await VerifyTelemetryAsync(factory, application, scratch, startup.Token).ConfigureAwait(false);
                Console.WriteLine("[package-fixtures] phase-ready=" + scenario);
            }
            FixtureProductChecks checks = new(inputs, scratch, factory);
            await checks.VerifyBootstrapAsync(root, timeout.Token).ConfigureAwait(false);
            if (actualOwners && scenario != "browser")
            {
                try
                {
                    await PackageNativeRunner.InvokeAsync("RunAsync", root, inputs, scratch, factory, application, scenario, timeout.Token).ConfigureAwait(false);
                    nativeCompleted.Add(scenario);
                    Console.WriteLine("[package-native] scenario=" + scenario + " total=1 passed=1 failed=0 skipped=0");
                }
                catch
                {
                    Console.WriteLine("[package-native] scenario=" + scenario + " total=1 passed=0 failed=1 skipped=0");
                    throw;
                }
                return null;
            }
            if (!actualOwners)
            {
                await PackageNativeRunner.InvokeAsync("InitializeAsync", root, inputs, scratch, factory, application, "main", timeout.Token).ConfigureAwait(false);
                await checks.SeedCompatibilityTenantAsync(timeout.Token).ConfigureAwait(false);
                await VerifyReadRecoveryAsync(root, factory, inputs, scratch, timeout.Token).ConfigureAwait(false);
            }
            if (actualOwners)
            {
                await PackageNativeRunner.InvokeAsync("SeedAsync", root, inputs, scratch, factory, application, "main", timeout.Token).ConfigureAwait(false);
                await checks.RegisterObservationsAsync(timeout.Token).ConfigureAwait(false);
            }
            FixtureTelemetry? telemetry = actualOwners ? new FixtureTelemetry(application,
                ["eventstore", "tenants", "projects", "projects-workers", "projects-ui", "folders", "folders-workers"]) : null;
            if (telemetry is not null) await telemetry.BeginAsync(timeout.Token).ConfigureAwait(false);
            Dictionary<string, string> browser = new()
            {
                ["CI"] = "true", ["E2E_LIVE_APPHOST"] = "1", ["E2E_PACKAGE_FIXTURES"] = "1",
                ["E2E_SUPPORTED_READ_APPHOST"] = actualOwners ? "1" : "0",
                ["E2E_RUN_ID"] = scratch.Isolation, ["BASE_URL"] = factory.GetEndpoint("projects-ui", "http").ToString(),
                ["API_URL"] = factory.GetEndpoint("projects", "http").ToString(),
                ["EVENTSTORE_API_URL"] = factory.GetEndpoint("eventstore", "http").ToString(),
                ["FIXTURE_API_URL"] = factory.GetEndpoint(actualOwners ? "browser-read-observer" : "live-fixtures", "http").ToString().TrimEnd('/'),
                ["KEYCLOAK_URL"] = new Uri(inputs.Authority).GetLeftPart(UriPartial.Authority),
                ["KEYCLOAK_CLIENT_ID"] = "supported-read-bootstrap", ["KEYCLOAK_REALM"] = "hexalith",
                ["TEST_USER_USERNAME"] = "actor-1", ["TEST_USER_PASSWORD"] = inputs.Password,
                ["E2E_FOREIGN_USERNAME"] = "foreign-actor", ["E2E_FOREIGN_PASSWORD"] = inputs.Password,
                ["TEST_TENANT_ID"] = inputs.Tenant, ["TEST_PRINCIPAL_ID"] = inputs.Subjects["actor-1"],
                ["E2E_BROWSER_SESSION_FILE"] = scratch.File("browser-session.json"),
                ["E2E_PACKAGE_OUTPUT"] = scratch.File("browser-output"),
                ["NODE_EXTRA_CA_CERTS"] = scratch.File("certificate.pem"),
                ["E2E_PROTECTED_FIXTURE_MARKERS"] = "[\"Synthetic project\",\"Synthetic descriptive metadata\",\"Restricted legacy\"]",
            };
            if (actualOwners)
                await BrowserAsync("actual-owner", ["specs/projects-supported-read-browser.spec.ts"], ["--workers", "1"],
                    workspace, browser, inputs, scratch, timeout.Token, browserResultFile).ConfigureAwait(false);
            else
            {
                foreach ((string phase, string[] selectors, string[] extra) in new[]
                {
                    ("smoke", new[] { "specs/live-apphost-startup.spec.ts", "specs/projects-authentication.spec.ts" }, Array.Empty<string>()),
                    ("full", Array.Empty<string>(), Array.Empty<string>()),
                    ("repeat", new[] { "specs/live-fixtures-lifecycle.spec.ts" }, new[] { "--repeat-each", "2" }),
                    ("retry", new[] { "specs/live-fixtures-retry.spec.ts" }, new[] { "--retries", "1", "--repeat-each", "2" }),
                })
                    await BrowserAsync(phase, selectors, extra, workspace, browser, inputs, scratch, timeout.Token).ConfigureAwait(false);
            }
            if (telemetry is not null) await telemetry.VerifyAsync(inputs.ProtectedValues, timeout.Token).ConfigureAwait(false);
            await checks.VerifyDurableStateAsync(actualOwners, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception failure) when (!cancellationToken.IsCancellationRequested)
        {
            foreach (string stage in FixtureDiagnostics.FailureStages(failure))
            {
                string label = stage.StartsWith("Hexalith.Projects.Integration.Tests.PackageRead", StringComparison.Ordinal)
                    ? "[package-native]" : "[package-fixtures]";
                Console.Error.WriteLine(label + " failure-stage=" + stage);
            }
            await FixtureDiagnostics.ResourcesAsync(application ?? factory.Application, inputs.ProtectedValues).ConfigureAwait(false);
            failureCategory = scenario + ":" + failure.GetType().Name;
            Console.Error.WriteLine("[package-fixtures] phase-failed=" + scenario + " failure-type=" + failure.GetType().Name);
        }
        finally
        {
            application ??= factory.Application;
            if (application is not null)
            {
                using CancellationTokenSource stop = new(TimeSpan.FromMinutes(2));
                await application.StopAsync(stop.Token).ConfigureAwait(false);
            }
        }
        return failureCategory;
    }

    private static async Task VerifyTelemetryAsync(PackageApplicationFactory factory, DistributedApplication application,
        FixtureScratch scratch, CancellationToken cancellation)
    {
        // The login URL contains a credential; keep it private and retain only endpoint authorities.
        Uri dashboard = await application.GetDashboardUrlAsync(cancellation).ConfigureAwait(false);
        Uri[] endpoints = [dashboard, factory.GetEndpoint("aspire-dashboard", "otlp-grpc"), factory.GetEndpoint("aspire-dashboard", "otlp-http")];
        foreach (Uri endpoint in endpoints)
        {
            if (!endpoint.IsLoopback || endpoint.Port <= 0 || endpoint.UserInfo.Length != 0)
                throw new InvalidOperationException("Package telemetry requires its owned allocated loopback receiver.");
            using System.Net.Sockets.TcpClient connection = new();
            await connection.ConnectAsync(endpoint.Host, endpoint.Port, cancellation).ConfigureAwait(false);
        }
        var configuration = application.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
        string key = configuration["AppHost:OtlpApiKey"] ?? throw new InvalidOperationException("Private telemetry authentication is missing.");
        using HttpClient client = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(10) };
        async Task<System.Net.HttpStatusCode> ExportAsync(bool authenticate)
        {
            using HttpRequestMessage request = new(HttpMethod.Post, new Uri(endpoints[2], "/v1/traces"));
            request.Content = new ByteArrayContent([]);
            request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/x-protobuf");
            if (authenticate) request.Headers.Add("x-otlp-api-key", key);
            using HttpResponseMessage response = await client.SendAsync(request, cancellation).ConfigureAwait(false);
            return response.StatusCode;
        }
        if (await ExportAsync(false).ConfigureAwait(false) is not (System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
            || await ExportAsync(true).ConfigureAwait(false) != System.Net.HttpStatusCode.OK)
            throw new InvalidOperationException("The actual telemetry receiver did not enforce its private export key.");
        using GrpcChannel channel = GrpcChannel.ForAddress(endpoints[1]);
        Marshaller<byte[]> bytes = Marshallers.Create<byte[]>(value => value, value => value);
        Method<byte[], byte[]> export = new(MethodType.Unary, "opentelemetry.proto.collector.trace.v1.TraceService", "Export", bytes, bytes);
        async Task<bool> ExportGrpcAsync(bool authenticate)
        {
            Metadata headers = [];
            if (authenticate) headers.Add("x-otlp-api-key", key);
            using AsyncUnaryCall<byte[]> call = channel.CreateCallInvoker().AsyncUnaryCall(export, host: null,
                new CallOptions(headers, DateTime.UtcNow.AddSeconds(10), cancellation), []);
            try { _ = await call.ResponseAsync.ConfigureAwait(false); return true; }
            catch (RpcException error) when (error.StatusCode is StatusCode.Unauthenticated or StatusCode.PermissionDenied) { return false; }
        }
        if (await ExportGrpcAsync(false).ConfigureAwait(false) || !await ExportGrpcAsync(true).ConfigureAwait(false))
            throw new InvalidOperationException("The actual gRPC telemetry receiver did not enforce its private export key.");
        using JsonDocument process = JsonDocument.Parse(await File.ReadAllBytesAsync(scratch.File("projects-process.json"), cancellation).ConfigureAwait(false));
        JsonElement workload = process.RootElement;
        int selectedPort = workload.GetProperty("otlpProtocol").GetString() switch
        {
            "grpc" => endpoints[1].Port, "http/protobuf" => endpoints[2].Port, _ => -1,
        };
        string expectedKeyHash = Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)));
        if (!workload.GetProperty("otlpLoopback").GetBoolean() || workload.GetProperty("otlpPort").GetInt32() != selectedPort
            || workload.GetProperty("otlpApiKeySha256").GetString() != expectedKeyHash)
            throw new InvalidOperationException("The actual Projects exporter is not bound to its authenticated allocated telemetry receiver.");
        await File.WriteAllTextAsync(scratch.File("telemetry-receiver.json"), JsonSerializer.Serialize(new
        {
            ownedLoopbackEndpointsVerified = true, unauthenticatedExportRefused = true, authenticatedExportAccepted = true,
            unauthenticatedGrpcExportRefused = true, authenticatedGrpcExportAccepted = true, actualWorkloadExporterVerified = true,
            ports = endpoints.Select(endpoint => endpoint.Port).ToArray(),
        }), cancellation).ConfigureAwait(false);
    }

    private static async Task BrowserAsync(string phase, string[] selectors, string[] extra, string workspace,
        Dictionary<string, string> environment, FixtureInputs inputs, FixtureScratch scratch, CancellationToken cancellationToken,
        string? browserResultFile = null)
    {
        environment["E2E_RUN_ID"] = phase == "actual-owner" ? scratch.Isolation : scratch.Isolation + "-" + phase;
        environment["E2E_FIXTURE_RETRY_PROBE"] = phase == "retry" ? "1" : "0";
        environment["E2E_FIXTURE_RETRY_DIRECTORY"] = scratch.File("retry-probes");
        environment["E2E_PROPOSAL_OBSERVATIONS_FILE"] = scratch.File(phase + "-proposal-observations.jsonl");
        environment["E2E_PACKAGE_OUTPUT"] = scratch.File(phase + "-output");
        environment["E2E_BROWSER_RESULT_FILE"] = browserResultFile ?? scratch.File(phase + "-result.json");
        string[] arguments = [Path.Combine(workspace, "node_modules/@playwright/test/cli.js"), "test", .. selectors,
            "--project", "chromium", "--workers", "2", "--retries", "0", .. extra];
        string output = await FixtureProcess.RunAsync("node", arguments, workspace, cancellationToken,
            environment, inputs.ProtectedValues, printOutput: true).ConfigureAwait(false);
        Match counts = Regex.Match(output, @"\[zero-live-skip\] collected=(\d+) skipped=(\d+) status=passed");
        if (!counts.Success || int.Parse(counts.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) <= 0
            || counts.Groups[2].Value != "0")
            throw new InvalidOperationException("The complete browser phase did not prove a nonempty zero-skip result: " + phase);
    }

    private static async Task VerifyReadRecoveryAsync(string root, PackageApplicationFactory factory, FixtureInputs inputs,
        FixtureScratch scratch, CancellationToken cancellationToken)
    {
        const string method = "Hexalith.Projects.Server.Tests.Queries.SupportedProjectReadHttpTests.ProtectedSdkDispatchAndReadsSurviveHostAndStoreClientRestart";
        string assembly = Path.Combine(root, "tests/Hexalith.Projects.Server.Tests/bin/Release/net11.0/Hexalith.Projects.Server.Tests.dll");
        string result = scratch.File("read-recovery.json");
        Dictionary<string, string> environment = new()
        {
            ["STORY61_DAPR_HTTP_ENDPOINT"] = factory.GetEndpoint("projects-dapr-cli", "http").ToString(),
            ["STORY61_DAPR_GRPC_ENDPOINT"] = factory.GetEndpoint("projects-dapr-cli", "grpc").ToString(),
        };
        await FixtureProcess.RunAsync("dotnet", [assembly, "-method", method, "-noColor", "-result-ctrf", result],
            root, cancellationToken, environment, inputs.ProtectedValues, printOutput: true).ConfigureAwait(false);
        using JsonDocument report = JsonDocument.Parse(await File.ReadAllBytesAsync(result, cancellationToken).ConfigureAwait(false));
        JsonElement tests = report.RootElement.GetProperty("results").GetProperty("tests");
        if (tests.GetArrayLength() != 1 || tests[0].GetProperty("status").GetString() != "passed")
            throw new InvalidOperationException("The real SDK host/store-client restart assertion did not pass without skips.");
    }
}
