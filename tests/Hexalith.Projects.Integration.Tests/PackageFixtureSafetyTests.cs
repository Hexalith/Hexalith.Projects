extern alias PackageFixtureHost;

namespace Hexalith.Projects.Integration.Tests;

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Reflection;
using System.Runtime.Loader;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;

using Hexalith.Projects.PackageFixtures;
using PackageHost = PackageFixtureHost::Hexalith.Projects.PackageFixtures.AppHost;

using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Shouldly;

using Xunit;

/// <summary>Checks fixture refusal, bounded readiness and owned cleanup without a live backend.</summary>
public sealed class PackageFixtureSafetyTests
{
    /// <summary>Detects missing paths, changed verbs and changed callers in the generated package receiver ACL.</summary>
    [Theory]
    [InlineData("missing")]
    [InlineData("verb")]
    [InlineData("caller")]
    public void PackageAclRefusesCallbackGrantDrift(string drift)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(
            Path.Combine(TestRepositoryRoot.Find(), "module", "hexalith.module-manifest.v2.json")));
        JsonArray operations = new([.. manifest.RootElement.GetProperty("modules").EnumerateArray().Single()
            .GetProperty("surfaces").GetProperty("interfaces").EnumerateArray()
            .Single(item => item.GetProperty("name").GetString() == "projects-domain")
            .GetProperty("invocationRules").EnumerateArray().Select(rule => (JsonNode)new JsonObject
            {
                ["name"] = rule.GetProperty("path").GetString()!.TrimStart('/'),
                ["httpVerb"] = JsonNode.Parse(rule.GetProperty("verbs").GetRawText()),
                ["action"] = "allow",
            })]);
        var policy = new JsonObject { ["appId"] = "eventstore", ["operations"] = operations };
        var acl = new JsonObject
        {
            ["spec"] = new JsonObject { ["accessControl"] = new JsonObject { ["policies"] = new JsonArray(policy) } },
        };
        using JsonDocument expected = JsonDocument.Parse(acl.ToJsonString());
        FixtureProductChecks.VerifyProjectsCallbackGrants(manifest.RootElement, expected.RootElement);

        JsonNode replay = operations.Single(operation => operation?["name"]?.GetValue<string>() == "replay-state")!;
        switch (drift)
        {
            case "missing": operations.Remove(replay); break;
            case "verb": replay["httpVerb"] = new JsonArray(JsonValue.Create("GET")); break;
            case "caller": policy["appId"] = "projects"; break;
        }
        using JsonDocument changed = JsonDocument.Parse(acl.ToJsonString());
        Should.Throw<InvalidOperationException>(() => FixtureProductChecks.VerifyProjectsCallbackGrants(manifest.RootElement, changed.RootElement))
            .Message.ShouldBe("Projects package fixture callback grants differ from the module manifest.");
    }

    /// <summary>Receipts use the same Linux start identity as the external process supervisor.</summary>
    [Fact]
    public async Task ProcessReceiptMatchesTheKernelStartTicks()
    {
        if (!OperatingSystem.IsLinux()) return;
        FixtureScratch scratch = new(actualOwners: true);
        await using var cleanup = scratch.ConfigureAwait(false);
        PackageProcessReceipt.Write(scratch.Directory, "projects");
        using JsonDocument receipt = JsonDocument.Parse(await File.ReadAllBytesAsync(scratch.File("projects-process.json"), TestContext.Current.CancellationToken));
        string stat = await File.ReadAllTextAsync("/proc/self/stat", TestContext.Current.CancellationToken);
        string expected = stat[(stat.LastIndexOf(')') + 2)..].Split(' ')[19];
        receipt.RootElement.GetProperty("pid").GetInt32().ShouldBe(Environment.ProcessId);
        receipt.RootElement.GetProperty("startTicks").GetString().ShouldBe(expected);
        receipt.RootElement.GetProperty("launcherStartTicks").GetString().ShouldBe(expected);
    }

    /// <summary>Transport diagnostics expose a finite status without raw private details.</summary>
    [Theory]
    [InlineData("Status(StatusCode=\"Unavailable\", Detail=\"private-token\")", "Unavailable")]
    [InlineData("{\"StatusCode\":\"DeadlineExceeded\",\"Detail\":\"private-token\"}", "DeadlineExceeded")]
    [InlineData("StatusCode=\"private-token\"", "")]
    [InlineData("StatusCode=\"Unavailable-private-token\"", "")]
    [InlineData("{\"Exception\":\"\\uD800\"}", "")]
    public void GrpcDiagnosticsOnlyKeepClosedStatuses(string content, string expected)
        => FixtureDiagnostics.GrpcStatus(content, ["private-token"]).ShouldBe(expected);

    /// <summary>Structured exception logs are decoded before status extraction and protected collisions are suppressed.</summary>
    [Fact]
    public void GrpcDiagnosticsKeepProtectedValuesPrivate()
    {
        string content = JsonSerializer.Serialize(new { Exception = "Status(StatusCode=\"PermissionDenied\", Detail=\"private-token\")" });
        FixtureDiagnostics.GrpcStatus(content, ["private-token"]).ShouldBe("PermissionDenied");
        FixtureDiagnostics.GrpcStatus(content, ["PermissionDenied"]).ShouldBeEmpty();
    }

    /// <summary>Failure stages keep owning method identities without exception data or source paths.</summary>
    [Fact]
    public async Task FailureStagesDoNotExposeExceptionData()
    {
        static async Task FailAsync()
        {
            await Task.Yield();
            throw new InvalidOperationException("private-token");
        }
        Exception failure = await Should.ThrowAsync<InvalidOperationException>(FailAsync);
        string[] stages = FixtureDiagnostics.FailureStages(failure);
        stages.ShouldNotBeEmpty();
        stages.Length.ShouldBeLessThanOrEqualTo(16);
        stages.ShouldContain(stage => stage.Contains(nameof(FailAsync), StringComparison.Ordinal));
        stages.ShouldAllBe(stage => !stage.Contains("private-token", StringComparison.Ordinal) && !stage.Contains("/", StringComparison.Ordinal));
    }

    /// <summary>The Release adapter cannot load in Production or without its explicit private activation.</summary>
    [Theory]
    [InlineData("Production", "1")]
    [InlineData("Development", null)]
    public void HostingStartupRefusesUnselectedEnvironments(string environment, string? enabled)
    {
        IHostBuilder builder = Host.CreateDefaultBuilder().UseEnvironment(environment).ConfigureWebHost(web =>
        {
            web.UseEnvironment(environment).UseKestrel().UseSetting("HEXALITH_PACKAGE_STARTUP", enabled).Configure(_ => { });
            new PackageHostingStartup().Configure(web);
        });
        Should.Throw<InvalidOperationException>(() => builder.Build()).Message.ShouldContain("private Development");
    }

    /// <summary>The driver's own authority and worker hosts do not activate the injected product adapter.</summary>
    [Fact]
    public void PrivateDriverHostsDoNotDiscoverTheProductAdapter()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(PackageHostingStartup).Assembly.FullName,
            Args = ["--preventHostingStartup=true"],
        });
        using WebApplication application = builder.Build();
        application.Configuration["preventHostingStartup"].ShouldBe("true");
    }

    /// <summary>Missing private context is refused before any real gateway service is resolved.</summary>
    [Fact]
    public void HostingStartupRequiresItsPrivateDirectory()
    {
        IHostBuilder builder = Host.CreateDefaultBuilder().UseEnvironment("Development").ConfigureWebHost(web =>
        {
            web.UseKestrel().UseSetting("HEXALITH_PACKAGE_STARTUP", "1").UseSetting("HEXALITH_PACKAGE_ROLE", "eventstore").Configure(_ => { });
            new PackageHostingStartup().Configure(web);
        });
        Should.Throw<InvalidOperationException>(() => builder.Build()).Message.ShouldContain("private fixture directory");
    }

    /// <summary>The Folder bridge cannot activate without its actual enrolled owner identity and proof key.</summary>
    [Fact]
    public async Task FolderAdapterRequiresItsActualOwnerIdentityAndProofKey()
    {
        FixtureScratch scratch = new(true);
        await using var cleanup = scratch.ConfigureAwait(true);
        IHostBuilder builder = Host.CreateDefaultBuilder().UseEnvironment("Development").ConfigureWebHost(web =>
        {
            web.UseKestrel().UseSetting("HEXALITH_PACKAGE_STARTUP", "1").UseSetting("HEXALITH_PACKAGE_ROLE", "folders")
                .UseSetting("HEXALITH_PACKAGE_DIRECTORY", scratch.Directory).UseSetting("DAPR_HTTP_ENDPOINT", "http://127.0.0.1:3500")
                .Configure(_ => { });
            new PackageHostingStartup().Configure(web);
        });
        Should.Throw<InvalidOperationException>(() => builder.Build()).Message.ShouldContain("actual owner identity and proof key");
    }

    /// <summary>Private resource shutdown cancels a blocked hosted service before the orchestrator stop deadline.</summary>
    [Fact]
    public async Task PrivateOwnerShutdownBoundsItsGracefulDrain()
    {
        FixtureScratch scratch = new(true);
        await using var cleanup = scratch.ConfigureAwait(true);
        BlockingShutdownService blocker = new();
        IHostBuilder builder = Host.CreateDefaultBuilder().UseEnvironment("Development").ConfigureWebHost(web =>
        {
            web.UseKestrel().UseUrls("http://127.0.0.1:0")
                .UseSetting("HEXALITH_PACKAGE_STARTUP", "1").UseSetting("HEXALITH_PACKAGE_ROLE", "projects")
                .UseSetting("HEXALITH_PACKAGE_DIRECTORY", scratch.Directory).UseSetting("DAPR_HTTP_ENDPOINT", "http://127.0.0.1:3500")
                .Configure(_ => { });
            new PackageHostingStartup().Configure(web);
        }).ConfigureServices(services => services.AddSingleton<IHostedService>(blocker));
        using IHost host = builder.Build();
        await host.StartAsync(TestContext.Current.CancellationToken);
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(10));
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        await host.StopAsync(deadline.Token);
        blocker.DrainCancelled.ShouldBeTrue();
        elapsed.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(8));
    }

    private sealed class BlockingShutdownService : IHostedService
    {
        internal bool DrainCancelled { get; private set; }
        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public async Task StopAsync(CancellationToken cancellationToken)
        {
            try { await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { DrainCancelled = true; }
        }
    }

    /// <summary>IPC refuses traversal, linked input and oversized output, and its scratch is disposed on failure.</summary>
    [Fact]
    public async Task AdapterIpcRefusesUnsafeInputAndBoundsOutput()
    {
        FixtureScratch scratch = new(false);
        string directory = scratch.Directory;
        await using (scratch.ConfigureAwait(true))
        {
            PackageIpcFiles files = new(directory, maximumBytes: 256);
            Should.Throw<IOException>(() => files.PathFor("../escape", ".request"));
            const string id = "0123456789abcdef0123456789abcdef";
            await scratch.WriteAsync("ordinary.json", "{}", CancellationToken.None).ConfigureAwait(true);
            File.CreateSymbolicLink(scratch.File(id + ".request"), scratch.File("ordinary.json"));
            await Should.ThrowAsync<IOException>(() => files.ReadAsync<JsonElement>(id, ".request", CancellationToken.None));
            await Should.ThrowAsync<IOException>(() => files.WriteAsync(id, ".response", new string('x', 300), CancellationToken.None));
            File.Exists(scratch.File(id + ".response")).ShouldBeFalse();
        }
        Directory.Exists(directory).ShouldBeFalse();
    }

    /// <summary>The owner adapter cannot expand its source or operate outside the inherited deadline.</summary>
    [Theory]
    [InlineData("platform:tenants", 30)]
    [InlineData("platform:global-administrators", -1)]
    [InlineData("platform:global-administrators", 60)]
    public void OwnerAdapterRefusesExpandedScopeAndDeadline(string scope, int seconds)
    {
        Hexalith.EventStore.Testing.OwnerSourceRead.OwnerSourceReadRequest request = new("0123456789abcdef0123456789abcdef",
            DateTimeOffset.UtcNow.AddSeconds(seconds), "administrator-bootstrap", scope, "global-administrators", "global-administrators");
        Should.Throw<InvalidOperationException>(() => PackageOwnerSelection.Validate(request));
    }

    /// <summary>Only the catalog's closed refusal codes leave structured resource diagnostics.</summary>
    [Theory]
    [InlineData(5130, "catalog-disagreement", "catalog-disagreement")]
    [InlineData(5130, "owner-trust-refused", "owner-trust-refused")]
    [InlineData(5130, "private-token", "")]
    [InlineData(2003, "catalog-disagreement", "")]
    public void CatalogDiagnosticsKeepOnlyKnownRefusalCodes(int eventId, string reason, string expected)
    {
        string content = JsonSerializer.Serialize(new { EventId = eventId, Message = "private-token", State = new { Reason = reason } });
        FixtureDiagnostics.CatalogRefusal(content, ["private-token"]).ShouldBe(expected);
    }

    /// <summary>Malformed resource records and fixture-protected values are suppressed.</summary>
    [Fact]
    public void CatalogDiagnosticsSuppressMalformedAndProtectedValues()
    {
        FixtureDiagnostics.CatalogRefusal("private-token", []).ShouldBeEmpty();
        FixtureDiagnostics.CatalogRefusal("{\"EventId\":5130,\"State\":{\"Reason\":\"\\uD800\"}}", []).ShouldBeEmpty();
        FixtureDiagnostics.CatalogRefusal("{\"EventId\":\"private-token\",\"State\":{\"Reason\":\"catalog-disagreement\"}}", []).ShouldBeEmpty();
        FixtureDiagnostics.CatalogRefusal("{\"EventId\":5130,\"State\":{\"Reason\":\"catalog-disagreement\"}}",
            ["catalog-disagreement"]).ShouldBeEmpty();
    }

    /// <summary>Aggregate bytes and stale or foreign administrator models cannot satisfy bootstrap readiness.</summary>
    [Theory]
    [InlineData("projection:global-administrators:singleton", "actor", "sequence:1", true)]
    [InlineData("AggregateActor||global-administrators", "actor", "sequence:1", false)]
    [InlineData("projection:global-administrators:singleton", "foreign", "sequence:1", false)]
    [InlineData("projection:global-administrators:singleton", "actor", null, false)]
    public void BootstrapRequiresItsPersistedAdministratorModel(string key, string actor, string? version, bool expected)
    {
        string data = JsonSerializer.Serialize(new { administrators = new[] { actor }, projectionVersion = version,
            projectedAt = DateTimeOffset.UtcNow });
        string observation = JsonSerializer.Serialize(new[] { new { key, data } });
        FixtureProductChecks.HasBootstrapProjection(observation, "actor").ShouldBe(expected);
    }

    /// <summary>Known redacted failure categories remain useful without exposing arbitrary diagnostic text.</summary>
    [Theory]
    [InlineData("Protected data diagnostic details were redacted. ReasonCode=protected-data-diagnostic-redacted; Stage=Processing.",
        "failureReasonCode=protected-data-diagnostic-redacted,failureStage=Processing")]
    [InlineData("Protected data diagnostic details were redacted. ReasonCode=logical-event-read-rejected; Stage=EventsStored.",
        "failureReasonCode=logical-event-read-rejected,failureStage=EventsStored")]
    [InlineData("Protected data diagnostic details were redacted. ReasonCode=private-token; Stage=Processing.", "")]
    [InlineData("Protected data diagnostic details were redacted. ReasonCode=protected-data-diagnostic-redacted; Stage=private-token.", "")]
    [InlineData("Protected data diagnostic details were redacted. ReasonCode=protected-data-diagnostic-redacted; Stage=Processing. private-token", "")]
    [InlineData("private-token with diagnostic details", "")]
    public void FailureDiagnosticsOnlyExposeKnownCategories(string reason, string expected)
    {
        FixtureDiagnostics.Status(new JsonObject { ["failureReason"] = reason }, ["private-token"]).ShouldBe(expected);
    }

    /// <summary>A fixture-protected value is suppressed even when it matches a known category.</summary>
    [Fact]
    public void FailureDiagnosticsKeepProtectedValuesSuppressed()
    {
        FixtureDiagnostics.Status(new JsonObject
        {
            ["failureReason"] = "Protected data diagnostic details were redacted. ReasonCode=protected-data-diagnostic-redacted; Stage=Processing.",
        }, ["Processing"]).ShouldBeEmpty();
    }

    /// <summary>A package fixture cannot activate in a production AppHost.</summary>
    [Fact]
    public void ProductionActivationIsRefusedBeforeReadingCredentials()
    {
        IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(
            new DistributedApplicationOptions { Args = ["--environment", "Production"], DisableDashboard = true });
        builder.Environment.EnvironmentName = "Production";
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [PackageHost.PackageCompatibilityComposition.EnabledConfigurationKey] = "true" });
        Should.Throw<InvalidOperationException>(() => PackageHost.PackageCompatibilityComposition.Configure(builder))
            .Message.ShouldContain("Development");
    }

    /// <summary>A missing Release output is an error rather than a child build.</summary>
    [Fact]
    public void MissingReleaseOutputIsRefused()
    {
        var metadata = new PackageHost.PrebuiltMetadata("Fixture.csproj", Path.Combine(AppContext.BaseDirectory, "missing-package-output", "Fixture.dll"));
        metadata.SuppressBuild.ShouldBeTrue();
        Should.Throw<InvalidOperationException>(() => metadata.ResolveReleaseAssembly()).Message.ShouldContain("Release output");
    }

#if !DEBUG
    /// <summary>The shared Release build must produce the exact launch targets, including external owner executables.</summary>
    [Fact]
    public void ReleaseBuildProvidesEveryPackageFixtureLaunchAssembly()
    {
        foreach (string project in new[]
        {
            "Hexalith.EventStore", "Hexalith.Tenants", "Hexalith.Folders.Server", "Hexalith.Folders.Workers",
            "Hexalith.Projects.Server", "Hexalith.Projects.UI", "Hexalith.Projects.E2E.Fixtures", "Hexalith.Projects.PackageFixtures",
        })
        {
            FixtureProjectMetadata(project).ResolveReleaseAssembly().ShouldEndWith(project + ".dll");
        }
    }

    /// <summary>The Folder startup adapter enrolls the actual owner's assembly without loading a second published identity.</summary>
    [Fact]
    public void FolderMetadataAdapterUsesTheHostContractIdentity()
    {
        const string prefix = "Hexalith.Folders.Authorization.";
        string hostPath = FixtureProjectMetadata("Hexalith.Folders.Server").ResolveReleaseAssembly();
        string output = Path.GetDirectoryName(hostPath)!;
        AssemblyLoadContext context = new("Fixture Folder owner", isCollectible: true);
        try
        {
            Assembly host = context.LoadFromAssemblyPath(hostPath);
            IServiceCollection services = new ServiceCollection();
            Should.Throw<InvalidOperationException>(() => PackageHostingStartup.EnrollFolderOwnerMetadataReader(services, typeof(PackageFixtureSafetyTests).Assembly));
            PackageHostingStartup.EnrollFolderOwnerMetadataReader(services, host);
            Assembly owner = context.Assemblies.Single(assembly => assembly.GetName().Name == "Hexalith.Folders");
            owner.Location.ShouldBe(Path.Combine(output, "Hexalith.Folders.dll"));
            Type contract = owner.GetType(prefix + "IOrganizationStreamSequenceReader", throwOnError: true)!;
            Type dapr = owner.GetType(prefix + "DaprOrganizationStreamSequenceReader", throwOnError: true)!;
            Type gateway = owner.GetType(prefix + "GatewayOrganizationStreamSequenceReader", throwOnError: true)!;
            services.TryAddSingleton(contract, dapr);
            services.Single().ServiceType.ShouldBe(contract);
            services.Single().ImplementationType.ShouldBe(gateway);
            Should.Throw<InvalidOperationException>(() => PackageHostingStartup.EnrollFolderOwnerMetadataReader(services, host));
        }
        finally
        {
            context.Unload();
        }
    }

    private static PackageHost.PrebuiltMetadata FixtureProjectMetadata(string project)
    {
        const string prefix = "PackageFixtureTarget:";
        string path = typeof(PackageHost.PrebuiltMetadata).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Select(metadata => metadata.Key)
            .Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
            .Select(key => key[prefix.Length..])
            .Single(candidate => Path.GetFileNameWithoutExtension(candidate) == project);
        return PackageHost.PrebuiltMetadata.ForProject(path);
    }
#endif

    /// <summary>The fixture launches only its selected Release assembly and preserves application arguments.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PrebuiltLaunchUsesOneReleaseAssemblyAndRejectsAmbiguity(bool withHttps)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            string project = Path.Combine(directory.FullName, "Fixture.csproj");
            File.WriteAllText(project, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
            string release = Directory.CreateDirectory(Path.Combine(directory.FullName, "bin", "Release", "net11.0")).FullName;
            string assembly = Path.Combine(release, "Fixture.dll");
            File.Copy(typeof(PackageFixtureSafetyTests).Assembly.Location, assembly);
            File.WriteAllText(Path.ChangeExtension(assembly, "runtimeconfig.json"), "{}");
            File.WriteAllText(Path.ChangeExtension(assembly, "deps.json"), "{}");
            var metadata = new PackageHost.PrebuiltMetadata(project, assembly);
            var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions { DisableDashboard = true });
            var fixture = PackageHost.PrebuiltProjectExtensions.AddPrebuiltProject(builder, "fixture", metadata, withHttps)
                .WithArgs("--authority");
            foreach (var endpoint in fixture.Resource.Annotations.OfType<EndpointAnnotation>())
            {
                bool https = endpoint.UriScheme == "https";
                endpoint.AllocatedEndpoint = new AllocatedEndpoint(endpoint, "127.0.0.1", https ? 46102 : 46101,
                    targetPortExpression: https ? "46202" : "46201");
            }
            var execution = await ExecutionConfigurationBuilder.Create(fixture.Resource)
                .WithEnvironmentVariablesConfig()
                .BuildAsync(builder.ExecutionContext, NullLogger.Instance, TestContext.Current.CancellationToken);
            var environment = execution.EnvironmentVariables.ToDictionary();
            environment["ASPNETCORE_URLS"].ShouldBe(withHttps
                ? "http://127.0.0.1:46201;https://127.0.0.1:46202" : "http://127.0.0.1:46201");
            if (withHttps) environment["ASPNETCORE_HTTPS_PORT"].ShouldBe("46102");
            else environment.ContainsKey("ASPNETCORE_HTTPS_PORT").ShouldBeFalse();
            fixture.Resource.WorkingDirectory.ShouldBe(directory.FullName);
            fixture.Resource.GetProjectMetadata().SuppressBuild.ShouldBeTrue();
            var arguments = new List<object>();
            foreach (var annotation in fixture.Resource.Annotations.OfType<CommandLineArgsCallbackAnnotation>())
                await annotation.Callback(new CommandLineArgsCallbackContext(arguments, fixture.Resource, TestContext.Current.CancellationToken));
            arguments.ShouldBe(new object[] { assembly, "--authority" });
            builder.Resources.ShouldNotContain(resource => resource.Name == "__dotnet-project-build");
            string duplicate = Directory.CreateDirectory(Path.Combine(release, "duplicate")).FullName;
            File.Copy(assembly, Path.Combine(duplicate, "Fixture.dll"));
            Should.Throw<InvalidOperationException>(() => PackageHost.PrebuiltProjectExtensions.AddPrebuiltProject(builder, "ambiguous", metadata))
                .Message.ShouldContain("ambiguous");
            File.Delete(assembly);
            Should.Throw<InvalidOperationException>(() => metadata.ResolveReleaseAssembly()).Message.ShouldContain("Missing");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>Unready resources terminate within the selected deadline and identify the failed stage.</summary>
    [Fact]
    public async Task ReadinessDeadlineFailsClosed()
    {
        InvalidOperationException failure = await Should.ThrowAsync<InvalidOperationException>(() =>
            FixtureReadiness.AwaitAsync(_ => Task.FromResult(false), "durable bootstrap", TimeSpan.FromMilliseconds(10), CancellationToken.None));
        failure.Message.ShouldContain("durable bootstrap");
        failure.InnerException.ShouldBeAssignableTo<OperationCanceledException>();
    }

    /// <summary>Failed starts still clean the exact recorded container, while cleanup failures make the lane red.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StartFailureRetainsCustodyAndCleanupFailureIsReported(bool cleanupFails)
    {
        const string id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        FixtureScratch? scratch = null;
        List<string[]> commands = [];
        async Task<string> Docker(string[] arguments, CancellationToken cancellationToken)
        {
            commands.Add(arguments);
            switch (arguments[0])
            {
                case "create":
                    await File.WriteAllTextAsync(arguments[Array.IndexOf(arguments, "--cidfile") + 1], id, cancellationToken).ConfigureAwait(false);
                    return id;
                case "start": throw new InvalidOperationException("controlled start failure");
                case "inspect": return JsonSerializer.Serialize(new Dictionary<string, string>
                    { ["hexalith.projects-package-fixtures"] = scratch!.Isolation });
                case "rm" when cleanupFails: throw new InvalidOperationException("controlled cleanup failure");
                default: return string.Empty;
            }
        }
        scratch = new FixtureScratch(actualOwners: false, Docker);
        string directory = scratch.Directory;
        try
        {
            await Should.ThrowAsync<InvalidOperationException>(() => scratch.ContainerAsync("redis", ["redis:6"], CancellationToken.None));
            if (cleanupFails) await Should.ThrowAsync<AggregateException>(async () => await scratch.DisposeAsync().ConfigureAwait(false));
            else await scratch.DisposeAsync();
            commands.Single(arguments => arguments[0] == "rm").ShouldBe(new[] { "rm", "--force", "--volumes", id });
            Directory.Exists(directory).ShouldBeFalse();
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }
}
