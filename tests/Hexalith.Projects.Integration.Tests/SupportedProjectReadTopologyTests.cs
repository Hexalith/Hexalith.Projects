namespace Hexalith.Projects.Integration.Tests;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using global::Aspire.Hosting.Dotnet;
using global::Aspire.Hosting.Eventing;
using global::Aspire.Hosting.Lifecycle;
using CommunityToolkit.Aspire.Hosting.Dapr;
using Hexalith.EventStore.Aspire;
using Hexalith.Projects.AppHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json.Nodes;
using Shouldly;
using YamlDotNet.Serialization;
using Xunit;

/// <summary>Checks isolation and authentication composition without starting external services.</summary>
public sealed class SupportedProjectReadTopologyTests : IDisposable
{
    private readonly List<string> _directories = [];
#if SUPPORTED_PROJECT_READ_SOURCE
    /// <summary>Checks the callback grants and receipt-key scope emitted by the actual supported-read AppHost profile.</summary>
    [Fact]
    public async Task SupportedReadAppHostComposesManifestCallbackGrantsAsync()
    {
        Dictionary<string, string?> inputs = ValidInputs();
        string discoveryPath = inputs["Projects:SupportedReads:DiscoveryConfiguration"]!;
        inputs[SupportedProjectReadFixtureProfile.EnabledConfigurationKey] = "true";
        inputs[SupportedProjectReadFixtureProfile.ConfigurationFileKey] = OrdinaryRunModeCompositionTests.CreateFixtureConfiguration(discoveryPath);

        var builder = await OrdinaryRunModeCompositionTests.CreateAsync(inputs).ConfigureAwait(true);
        await using var lifetime = builder.ConfigureAwait(true);

        await OrdinaryRunModeCompositionTests.VerifyProjectsCallbackGrantsAsync(builder).ConfigureAwait(true);
        await OrdinaryRunModeCompositionTests.VerifyHumanAuthorityReceiptKeyScopeAsync(builder, inputs["Projects:SupportedReads:ReceiptKey"]!, foldersVerify: true).ConfigureAwait(true);
    }
#endif

    /// <summary>Keeps the existing topology unchanged unless the new lane is explicitly selected.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    [InlineData("yes")]
    public void DisabledProfileDoesNotRequirePrivateConfiguration(string? enabled)
    {
        IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [SupportedProjectReadFixtureProfile.EnabledConfigurationKey] = enabled });
        SupportedProjectReadFixtureProfile.Configure(builder);
        SupportedProjectReadFixtureProfile.IsEnabled(builder.Configuration).ShouldBeFalse();
        builder.Resources.ShouldBeEmpty();
    }

    /// <summary>Rejects shared dependencies and conflicting browser/security profiles before resource mutation.</summary>
    [Theory]
    [InlineData("Dapr:RedisHost", "127.0.0.1:6379")]
    [InlineData("Dapr:PlacementHostAddress", "127.0.0.1:50005")]
    [InlineData("Dapr:SchedulerHostAddress", "127.0.0.1:50006")]
    [InlineData("Dapr:RedisHost", "192.0.2.1:6380")]
    [InlineData("Projects:E2E:LiveFixtures", "true")]
    [InlineData("EnableKeycloak", "true")]
    [InlineData("KeycloakPersistent", "true")]
    [InlineData("Projects:SupportedReads:IsolationId", "default")]
    [InlineData("Projects:SupportedReads:UserIssuer", "http://127.0.0.1:5000/users")]
    [InlineData("Projects:SupportedReads:CatalogDigestKey", "invalid-base64")]
    [InlineData("Projects:SupportedReads:CatalogDigestKey", "c2hvcnQ=")]
    [InlineData("Projects:SupportedReads:TenantsSecret", "")]
    [InlineData("Projects:SupportedReads:TenantOwnerPrivateKey", "")]
    [InlineData("Projects:SupportedReads:TenantOwnerPublicKey", "")]
    [InlineData("Projects:SupportedReads:BootstrapPassword", "")]
    [InlineData("Projects:SupportedReads:InvocationDirectory", "relative/catalog-invocations")]
    public void InvalidConfigurationFailsBeforeComposition(string key, string value)
    {
        IConfigurationRoot configuration = new ConfigurationBuilder().AddInMemoryCollection(ValidInputs()).Build();
        configuration[key] = value;
        Should.Throw<InvalidOperationException>(() => SupportedProjectReadFixtureProfile.Validate(configuration));
    }

    /// <summary>Rejects mDNS and reused discovery files before any sidecar can resolve a foreign host.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DiscoveryMustUseFreshPrivateSqlite(bool reused)
    {
        Dictionary<string, string?> inputs = ValidInputs();
        string path = inputs["Projects:SupportedReads:DiscoveryConfiguration"]!;
        if (reused)
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(path)!, "registry.sqlite"), "already owned");
        else
            File.WriteAllText(path, File.ReadAllText(path).Replace("sqlite", "mdns", StringComparison.Ordinal));
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(inputs).Build();
        Should.Throw<InvalidOperationException>(() => SupportedProjectReadFixtureProfile.Validate(configuration));
    }

    /// <summary>Private testing transport never accepts a sibling directory, a link or shared IPC permissions.</summary>
    [Theory]
    [InlineData("missing")]
    [InlineData("foreign")]
    [InlineData("symlink")]
    [InlineData("shared")]
    public void InvocationDirectoryMustBeExactAndPrivate(string fault)
    {
        Dictionary<string, string?> inputs = ValidInputs();
        string path = inputs["Projects:SupportedReads:InvocationDirectory"]!;
        if (fault is "missing" or "symlink") Directory.Delete(path);
        if (fault == "foreign") inputs["Projects:SupportedReads:InvocationDirectory"] = Path.GetDirectoryName(path);
        if (fault == "symlink") Directory.CreateSymbolicLink(path, Path.GetDirectoryName(path)!);
        if (fault == "shared" && !OperatingSystem.IsWindows()) File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead);
        if (fault == "shared" && OperatingSystem.IsWindows()) return;
        Should.Throw<InvalidOperationException>(() => SupportedProjectReadFixtureProfile.Validate(new ConfigurationBuilder().AddInMemoryCollection(inputs).Build()));
    }

    /// <summary>Bootstrap source proof has separate exact private owner custody.</summary>
    [Theory]
    [InlineData("missing")]
    [InlineData("foreign")]
    [InlineData("symlink")]
    [InlineData("shared")]
    public void OwnerSourceReadDirectoryMustBeExactAndPrivate(string fault)
    {
        Dictionary<string, string?> inputs = ValidInputs();
        string path = inputs["Projects:SupportedReads:OwnerSourceReadDirectory"]!;
        if (fault is "missing" or "symlink") Directory.Delete(path);
        if (fault == "foreign") inputs["Projects:SupportedReads:OwnerSourceReadDirectory"] = inputs["Projects:SupportedReads:InvocationDirectory"];
        if (fault == "symlink") Directory.CreateSymbolicLink(path, Path.GetDirectoryName(path)!);
        if (fault == "shared" && !OperatingSystem.IsWindows()) File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead);
        if (fault == "shared" && OperatingSystem.IsWindows()) return;
        Should.Throw<InvalidOperationException>(() => SupportedProjectReadFixtureProfile.Validate(new ConfigurationBuilder().AddInMemoryCollection(inputs).Build()));
    }

    /// <summary>Rejects an invalid baseline resiliency policy before adding private owner resources.</summary>
    [Fact]
    public void InvalidBaselineResiliencyFailsBeforeComposition()
    {
        IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder();
        Dictionary<string, string?> inputs = ValidInputs();
        builder.Configuration.AddInMemoryCollection(inputs);
        string components = Path.Combine(Path.GetDirectoryName(inputs["Projects:SupportedReads:CertificatePath"])!, "invalid-components");
        _ = Directory.CreateDirectory(components);
        File.WriteAllText(Path.Combine(components, "resiliency.yaml"), "apiVersion: dapr.io/v1alpha1\nkind: Component\n");
        string fixture = Path.Combine(TestRepositoryRoot.Find(), "tests", "Hexalith.Projects.E2E.Fixtures", "Hexalith.Projects.E2E.Fixtures.csproj");
        var eventstore = builder.AddDotnetProject("eventstore", fixture);
        var tenants = builder.AddDotnetProject("tenants", fixture);
        var projects = builder.AddDotnetProject("projects", fixture);
        var workers = builder.AddDotnetProject("projects-workers", fixture);
        Should.Throw<InvalidOperationException>(() =>
            SupportedProjectReadFixtureProfile.AddResources(builder, eventstore, tenants, projects, workers, components));
        builder.Resources.Any(resource => resource.Name == "folders").ShouldBeFalse();
    }

    /// <summary>Recovery narrows only Projects freshness while the Folder owner keeps its fixture budget.</summary>
    [Theory]
    [InlineData("main", "7.00:00:00")]
    [InlineData("duplicate", "7.00:00:00")]
    [InlineData("full-replay", "7.00:00:00")]
    [InlineData("tenant-access-recovery", "00:01:30")]
    public async Task RecoveryFreshnessIsScopedToItsExistingPrivateProfile(string scenario, string projectFreshnessBudget)
    {
        IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder();
        Dictionary<string, string?> inputs = ValidInputs();
        inputs["Projects:SupportedReads:Scenario"] = scenario;
        builder.Configuration.AddInMemoryCollection(inputs);
        string fixture = Path.Combine(TestRepositoryRoot.Find(), "tests", "Hexalith.Projects.E2E.Fixtures", "Hexalith.Projects.E2E.Fixtures.csproj");
        var projects = builder.AddDotnetProject("projects", fixture)
            .WithEnvironment("Projects__TenantAccess__MutationFreshnessBudget", "7.00:00:00")
            .WithEnvironment("Projects__TenantAccess__DiagnosticStalenessBudget", "7.00:00:00");
        SupportedProjectReadFixtureProfile.AddResources(builder, builder.AddDotnetProject("eventstore", fixture), builder.AddDotnetProject("tenants", fixture),
            projects, builder.AddDotnetProject("projects-workers", fixture), Path.Combine(TestRepositoryRoot.Find(), "src", "Hexalith.Projects.AppHost", "DaprComponents"));
        IReadOnlyDictionary<string, object> environment = await EnvironmentAsync(projects.Resource, builder.ExecutionContext);
        environment["Projects__TenantAccess__MutationFreshnessBudget"].ShouldBe(projectFreshnessBudget);
        environment["Projects__TenantAccess__DiagnosticStalenessBudget"].ShouldBe(projectFreshnessBudget);
        var folders = builder.Resources.OfType<DotnetProjectResource>().Single(resource => resource.Name == "folders");
        var folderEnvironment = await EnvironmentAsync(folders, builder.ExecutionContext);
        folderEnvironment["Folders__TenantAccess__MutationFreshnessBudget"].ShouldBe("01:00:00");
        folderEnvironment["Folders__TenantAccess__DiagnosticStalenessBudget"].ShouldBe("01:00:00");
    }

    /// <summary>Uses real Folder projects and preserves bound trust, command/project grants and secret parameters.</summary>
    [Fact]
    public async Task EnabledProfileComposesRealOwnersAndDistinctTrustAsync()
    {
        IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder();
        Dictionary<string, string?> inputs = ValidInputs();
        builder.Configuration.AddInMemoryCollection(inputs);
        string fixtureProject = Path.Combine(TestRepositoryRoot.Find(), "tests", "Hexalith.Projects.E2E.Fixtures", "Hexalith.Projects.E2E.Fixtures.csproj");
        var gateway = builder.AddDotnetProject("eventstore", fixtureProject);
        var tenants = builder.AddDotnetProject("tenants", fixtureProject);
        var projects = builder.AddDotnetProject("projects", fixtureProject);
        var workers = builder.AddDotnetProject("projects-workers", fixtureProject);
        string components = Path.Combine(TestRepositoryRoot.Find(), "src", "Hexalith.Projects.AppHost", "DaprComponents");
        SupportedProjectReadFixtureProfile.AddResources(builder, gateway, tenants, projects, workers, components);
        DotnetProjectResource folders = builder.Resources.OfType<DotnetProjectResource>().Single(resource => resource.Name == "folders");
        IDaprComponentResource conversationStore = builder.Resources.OfType<IDaprComponentResource>()
            .Single(resource => resource.Name == Hexalith.Projects.Server.Projections.ConversationStartSetup.ConversationStartSetupProjectionHandler.StoreName);
        conversationStore.Type.ShouldBe("state.redis");
        folders.GetProjectMetadata().ProjectPath.ShouldEndWith("Hexalith.Folders.Server.csproj");
        builder.Resources.OfType<DotnetProjectResource>().Single(resource => resource.Name == "folders-workers")
            .GetProjectMetadata().ProjectPath.ShouldEndWith("Hexalith.Folders.Workers.csproj");
        builder.Resources.OfType<ParameterResource>().ShouldAllBe(parameter => parameter.Secret);
        IReadOnlyDictionary<string, object> environment = await EnvironmentAsync(gateway.Resource, builder.ExecutionContext);
        environment["EventStore__Testing__NativeSourceReadDiagnostics__Enabled"].ShouldBe("true");
        environment["EventStore__Testing__AtomicNativeMetadataInspection__Enabled"].ShouldBe("true");
        environment["Authentication__JwtBearer__Issuer"].ShouldBe("https://127.0.0.1:54321/users");
        environment["Authentication__WorkloadJwtBearer__Issuer"].ShouldBeOfType<ReferenceExpression>();
        environment["Authentication__WorkloadIssuer__ClientSecret"].ShouldBeOfType<ParameterResource>().Secret.ShouldBeTrue();
        DotnetProjectResource authority = builder.Resources.OfType<DotnetProjectResource>().Single(resource => resource.Name == "supported-read-authority");
        environment = await EnvironmentAsync(authority, builder.ExecutionContext);
        environment["Authentication__WorkloadAuthority__SigningCertificatePassword"].ShouldBeOfType<ParameterResource>().Secret.ShouldBeTrue();
        environment["Authentication__WorkloadAuthority__Grants__0__AllowQueryAuthorityDigest"].ShouldBe("true");
        environment["Authentication__WorkloadAuthority__Grants__0__Operations__1"].ShouldBe("domain-service:process");
        environment["Authentication__WorkloadAuthority__Grants__0__Operations__2"].ShouldBe("domain-service:project");
        environment["Authentication__WorkloadAuthority__Grants__0__Bindings__eventstore:bound-domain__0"].ShouldBe("projects");
        environment["Authentication__WorkloadAuthority__Grants__3__Operations__0"].ShouldBe("eventstore:owner-authority-query");
        environment["Authentication__WorkloadAuthority__Grants__4__Operations__0"].ShouldBe("eventstore:command-submit");
        environment["Authentication__WorkloadAuthority__Grants__4__ClientSecretSha256"].ShouldBe(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(inputs["Projects:SupportedReads:TenantsSecret"]!))));
        environment["Authentication__WorkloadAuthority__Grants__6__Operations__0"].ShouldBe("eventstore:stream-read");
        environment["Authentication__WorkloadAuthority__Grants__6__AllowUnbound"].ShouldBe("false");
        environment["Authentication__WorkloadAuthority__Grants__6__Surface"].ShouldBe("service");
        environment["Authentication__WorkloadAuthority__Grants__6__Bindings__eventstore:bound-tenant__0"].ShouldBe("fixture-tenant");
        environment["Authentication__WorkloadAuthority__Grants__6__Bindings__eventstore:bound-tenant__1"].ShouldBe("fixture-foreign");
        environment["Authentication__WorkloadAuthority__Grants__6__Bindings__eventstore:bound-domain__0"].ShouldBe("folders");
        environment["Authentication__WorkloadAuthority__Grants__6__Operations__1"].ShouldBe("eventstore:stream-scan-native");
        environment.Keys.Count(key => key.StartsWith("Authentication__WorkloadAuthority__Grants__6__Operations__", StringComparison.Ordinal)).ShouldBe(2);
        environment["Authentication__WorkloadAuthority__Grants__7__Workload"].ShouldBe("folders-workers");
        environment["Authentication__WorkloadAuthority__Grants__7__Operations__0"].ShouldBe("eventstore:stream-read");
        environment["Authentication__WorkloadAuthority__Grants__7__Operations__1"].ShouldBe("eventstore:stream-scan-native");
        environment.Keys.Count(key => key.StartsWith("Authentication__WorkloadAuthority__Grants__7__Operations__", StringComparison.Ordinal)).ShouldBe(2);
        environment["Authentication__WorkloadAuthority__Grants__7__AllowUnbound"].ShouldBe("false");
        environment["Authentication__WorkloadAuthority__Grants__7__Bindings__eventstore:bound-domain__0"].ShouldBe("folders");
        environment["Authentication__WorkloadAuthority__Grants__7__Bindings__eventstore:bound-tenant__0"].ShouldBe("fixture-tenant");
        environment["Authentication__WorkloadAuthority__Grants__7__Bindings__eventstore:bound-tenant__1"].ShouldBe("fixture-foreign");
        environment["Authentication__WorkloadAuthority__Grants__5__Operations__0"].ShouldBe("eventstore:stream-read");
        environment["Authentication__WorkloadAuthority__Grants__5__AllowUnbound"].ShouldBe("false");
        environment["Authentication__WorkloadAuthority__Grants__5__Workload"].ShouldBe("tenants");
        environment["Authentication__WorkloadAuthority__Grants__5__Bindings__eventstore:bound-tenant__0"].ShouldBe("platform:global-administrators");
        environment["Authentication__WorkloadAuthority__Grants__5__Bindings__eventstore:bound-domain__0"].ShouldBe("global-administrators");
        environment.Keys.Count(key => key.StartsWith("Authentication__WorkloadAuthority__Grants__5__Operations__", StringComparison.Ordinal)).ShouldBe(1);
        environment.Keys.Count(key => key.StartsWith("Authentication__WorkloadAuthority__Grants__5__Bindings__", StringComparison.Ordinal)).ShouldBe(2);
        var folderEnvironment = await EnvironmentAsync(folders, builder.ExecutionContext);
        folderEnvironment["Folders__TenantAccess__MutationFreshnessBudget"].ShouldBe("01:00:00");
        folderEnvironment["Folders__TenantAccess__DiagnosticStalenessBudget"].ShouldBe("01:00:00");
        folderEnvironment["Folders__EventStore__OwnerMetadataReads__Enabled"].ShouldBe("true");
        folderEnvironment["Folders__EventStore__OwnerMetadataReads__DiagnosticsEnabled"].ShouldBe("true");
        folderEnvironment["Authentication__BoundStreamRead__PrivateKey"].ShouldBeOfType<ParameterResource>().Secret.ShouldBeTrue();
        var scanKey = folderEnvironment["Authentication__NativeSourceScan__PrivateKey"].ShouldBeOfType<ParameterResource>();
        scanKey.Secret.ShouldBeTrue();
        scanKey.ShouldNotBeSameAs(folderEnvironment["Authentication__BoundStreamRead__PrivateKey"]);
        var workerEnvironment = await EnvironmentAsync(builder.Resources.Single(resource => resource.Name == "folders-workers"), builder.ExecutionContext);
        var workerKey = workerEnvironment["Authentication__NativeSourceScan__PrivateKey"].ShouldBeOfType<ParameterResource>();
        workerKey.Secret.ShouldBeTrue();
        workerKey.ShouldNotBeSameAs(scanKey);
        workerEnvironment["Authentication__WorkloadIssuer__Workload"].ShouldBe("folders-workers");
        workerEnvironment["Authentication__WorkloadIssuer__ClientSecret"].ShouldBeOfType<ParameterResource>()
            .ShouldNotBeSameAs(folderEnvironment["Authentication__WorkloadIssuer__ClientSecret"]);
        IReadOnlyDictionary<string, object> tenantEnvironment = await EnvironmentAsync(tenants.Resource, builder.ExecutionContext);
        tenantEnvironment["EventStore__Authentication__TokenEndpoint"].ShouldBe("https://127.0.0.1:54321/users/token");
        tenantEnvironment["EventStore__Authentication__ClientId"].ShouldBe("supported-read-bootstrap");
        tenantEnvironment["EventStore__Authentication__Username"].ShouldBe("actor-1");
        tenantEnvironment["EventStore__Authentication__Password"].ShouldBeOfType<ParameterResource>().Secret.ShouldBeTrue();
        tenantEnvironment["Authentication__WorkloadIssuer__ClientSecret"].ShouldBeOfType<ParameterResource>().Secret.ShouldBeTrue();
        tenantEnvironment["Authentication__BoundStreamRead__PrivateKey"].ShouldBeOfType<ParameterResource>().Secret.ShouldBeTrue();
        tenantEnvironment["Tenants__BootstrapBoundWorkloadEnabled"].ShouldBe("true");
        tenantEnvironment["Tenants__BootstrapGlobalAdminEnabled"].ShouldBe("true");
        tenantEnvironment["Tenants__BootstrapGlobalAdminUserId"].ShouldBe("actor-1");
        IReadOnlyDictionary<string, object> gatewayEnvironment = await EnvironmentAsync(gateway.Resource, builder.ExecutionContext);
        gatewayEnvironment["Authentication__BoundCommand__AllowedDomains__tenants"].ShouldBe("global-administrators");
        gatewayEnvironment["Authentication__BoundStreamRead__MetadataOnlyCallers__folders-workers"].ShouldBe("true");
        gatewayEnvironment["Authentication__NativeSourceScan__AllowedDomains__folders"].ShouldBe("folders");
        gatewayEnvironment["Authentication__NativeSourceScan__AllowedDomains__folders-workers"].ShouldBe("folders");
        // Replay the removed, later Infrastructure assignments through Aspire's actual callbacks.
        // Equal final dictionaries prove that they rewrote only identical existing values.
        _ = tenants.WithEnvironment("Tenants__BootstrapBoundWorkloadEnabled", "true")
            .WithEnvironment("Tenants__BootstrapGlobalAdminEnabled", "true")
            .WithEnvironment("Tenants__BootstrapGlobalAdminUserId", "actor-1");
        _ = gateway.WithEnvironment("Authentication__BoundCommand__AllowedDomains__tenants", "global-administrators");
        IReadOnlyDictionary<string, object> previousTenantEnvironment = await EnvironmentAsync(tenants.Resource, builder.ExecutionContext);
        IReadOnlyDictionary<string, object> previousGatewayEnvironment = await EnvironmentAsync(gateway.Resource, builder.ExecutionContext);
        previousTenantEnvironment.Count.ShouldBe(tenantEnvironment.Count);
        previousGatewayEnvironment.Count.ShouldBe(gatewayEnvironment.Count);
        foreach ((string key, object value) in tenantEnvironment) { previousTenantEnvironment[key].ShouldBe(value); }
        foreach ((string key, object value) in gatewayEnvironment) { previousGatewayEnvironment[key].ShouldBe(value); }
        TestContext.Current.TestOutputHelper!.WriteLine(System.Text.Json.JsonSerializer.Serialize(new
        {
            DuplicateBootstrapAssignmentsEquivalent = true,
            TenantEnvironmentEntries = tenantEnvironment.Count,
            GatewayEnvironmentEntries = gatewayEnvironment.Count,
        }));
        foreach (DotnetProjectResource resource in builder.Resources.OfType<DotnetProjectResource>().Where(resource => resource.Name != "supported-read-authority"))
        {
            (await EnvironmentAsync(resource, builder.ExecutionContext))["EventStore__RouteCatalog__ScopedDecodeReuse"].ShouldBe("true");
            (await EnvironmentAsync(resource, builder.ExecutionContext))["EventStore__RouteCatalog__SerializeLocalLeaseRelease"].ShouldBe("false");
            (await EnvironmentAsync(resource, builder.ExecutionContext))["EventStore__RouteCatalog__RetainValidatedCatalogBytes"].ShouldBe("true");
            (await EnvironmentAsync(resource, builder.ExecutionContext))["EventStore__RouteCatalog__ReuseHeldMetadataDispatch"]
                .ShouldBe(resource.Name == "folders" ? "true" : "false");
            DaprSidecarAnnotation annotation = resource.Annotations.OfType<DaprSidecarAnnotation>().Single();
            annotation.Sidecar.Annotations.OfType<DaprComponentReferenceAnnotation>()
                .Any(reference => ReferenceEquals(reference.Component, conversationStore)).ShouldBe(resource.Name == "projects");
            DaprSidecarOptions options = annotation.Sidecar.Annotations.OfType<DaprSidecarOptionsAnnotation>().Single().Options;
            string selectedDirectory = resource.Name switch
            {
                "eventstore" => Path.Combine(Path.GetDirectoryName(inputs["Projects:SupportedReads:CertificatePath"])!, "components"),
                "projects" => Path.Combine(Path.GetDirectoryName(inputs["Projects:SupportedReads:CertificatePath"])!, "components-projects"),
                _ => components,
            };
            options.ResourcesPaths.ShouldBe([selectedDirectory]);
            var sidecar = await EnvironmentAsync(annotation.Sidecar, builder.ExecutionContext);
            sidecar["NAMESPACE"].ShouldBe(inputs["Projects:SupportedReads:IsolationId"]);
            sidecar["APP_API_TOKEN"].ShouldBeOfType<ParameterResource>().Secret.ShouldBeTrue();
        }
        using System.Text.Json.JsonDocument policy = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(
            Path.Combine(Path.GetDirectoryName(inputs["Projects:SupportedReads:CertificatePath"])!, "components", "owner-resiliency.yaml")));
        policy.RootElement.GetProperty("scopes").EnumerateArray().Select(value => value.GetString()).ShouldBe(["eventstore"]);
        var specification = policy.RootElement.GetProperty("spec");
        var targets = specification.GetProperty("targets").GetProperty("apps");
        targets.EnumerateObject().Select(target => target.Name).Order(StringComparer.Ordinal)
            .ShouldBe(["eventstore", "folders", "projects", "projects-workers", "tenants"]);
        var target = targets.GetProperty("folders");
        string timeout = target.GetProperty("timeout").GetString()!;
        var deadlines = specification.GetProperty("policies").GetProperty("timeouts");
        deadlines.EnumerateObject().Count().ShouldBe(4);
        string ownerTimeout = deadlines.GetProperty(timeout).GetString()!;
        ownerTimeout.ShouldBe("3s");
        double ownerSeconds = double.Parse(ownerTimeout.TrimEnd('s'), System.Globalization.CultureInfo.InvariantCulture);
        string retry = target.GetProperty("retry").GetString()!;
        specification.GetProperty("policies").GetProperty("retries").GetProperty(retry).GetProperty("maxRetries").GetInt32().ShouldBe(0);
        foreach (var app in targets.EnumerateObject().Where(app => app.Name is "projects" or "folders"))
        {
            app.Value.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ShouldBe(["retry", "timeout"]);
            app.Value.GetProperty("retry").GetString().ShouldBe(retry);
        }
        IReadOnlyDictionary<string, object> projectEnvironment = await EnvironmentAsync(projects.Resource, builder.ExecutionContext);
        string operationTimeout = projectEnvironment["EventStore__OwnerQueries__OperationTimeout"].ToString()!;
        operationTimeout.ShouldBe("00:00:04");
        double wholeOwnerSeconds = TimeSpan.Parse(operationTimeout, System.Globalization.CultureInfo.InvariantCulture).TotalSeconds;
        string defaults = File.ReadAllText(Path.Combine(components, "resiliency.yaml"));
        object sourcePolicy = new DeserializerBuilder().WithAttemptingUnquotedStringTypeDeserialization().Build().Deserialize<object>(defaults);
        JsonNode original = JsonNode.Parse(new SerializerBuilder().JsonCompatible().Build().Serialize(sourcePolicy))!;
        JsonNode selected = JsonNode.Parse(policy.RootElement.GetRawText())!;
        foreach (string unchanged in new[] { "eventstore", "tenants", "projects-workers" })
            JsonNode.DeepEquals(original["spec"]!["targets"]!["apps"]![unchanged], selected["spec"]!["targets"]!["apps"]![unchanged]).ShouldBeTrue();
        JsonNode projectPolicy = JsonNode.Parse(File.ReadAllText(Path.Combine(
            Path.GetDirectoryName(inputs["Projects:SupportedReads:CertificatePath"])!, "components-projects", "projects-resiliency.yaml")))!;
        projectPolicy["scopes"]!.AsArray().Select(value => value!.GetValue<string>()).ShouldBe(["projects"]);
        JsonNode.DeepEquals(original["spec"]!["targets"]!["apps"], projectPolicy["spec"]!["targets"]!["apps"]).ShouldBeTrue();
        foreach (JsonNode document in new[] { selected, projectPolicy })
        {
            var originalComponents = original["spec"]!["targets"]!["components"]!.AsObject();
            var selectedComponents = document["spec"]!["targets"]!["components"]!.AsObject();
            selectedComponents.Select(pair => pair.Key).Order(StringComparer.Ordinal).ShouldBe(originalComponents.Select(pair => pair.Key).Order(StringComparer.Ordinal));
            JsonNode.DeepEquals(originalComponents["pubsub"], selectedComponents["pubsub"]).ShouldBeTrue();
            JsonNode.DeepEquals(originalComponents["statestore"]!["inbound"], selectedComponents["statestore"]!["inbound"]).ShouldBeTrue();
            var stateTarget = selectedComponents["statestore"]!["outbound"]!.AsObject();
            stateTarget.Select(pair => pair.Key).Order(StringComparer.Ordinal).ShouldBe(["retry", "timeout"]);
            stateTarget["timeout"]!.GetValue<string>().ShouldBe(originalComponents["statestore"]!["outbound"]!["timeout"]!.GetValue<string>());
            document["spec"]!["policies"]!["timeouts"]![stateTarget["timeout"]!.GetValue<string>()]!.GetValue<string>().ShouldBe("15s");
            document["spec"]!["policies"]!["retries"]![stateTarget["retry"]!.GetValue<string>()]!["maxRetries"]!.GetValue<int>().ShouldBe(0);
            foreach (var section in original["spec"]!["policies"]!.AsObject())
                foreach (var entry in section.Value!.AsObject())
                    JsonNode.DeepEquals(entry.Value, document["spec"]!["policies"]![section.Key]![entry.Key]).ShouldBeTrue();
        }
        System.Text.RegularExpressions.Regex.IsMatch(defaults,
            @"(?m)^      projects:\r?\n(?:        [^\n]*\r?\n)*?        timeout: projectsServiceInvocationTimeout").ShouldBeTrue();
        string enclosing = System.Text.RegularExpressions.Regex.Match(defaults, @"projectsServiceInvocationTimeout:\s*(\d+)s").Groups[1].Value;
        enclosing.ShouldBe("10");
        deadlines.GetProperty(targets.GetProperty("projects").GetProperty("timeout").GetString()!).GetString().ShouldBe(enclosing + "s");
        ownerSeconds.ShouldBeGreaterThan(0);
        ownerSeconds.ShouldBeLessThan(wholeOwnerSeconds);
        (wholeOwnerSeconds * 2).ShouldBeLessThan(double.Parse(enclosing, System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>The canonical helper replaces initial control-plane syntax for every real owner and worker.</summary>
    [Fact]
    public async Task CanonicalMtlsReplacesAllSixSidecarControlPlaneBindingsAsync()
    {
        IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder();
        Dictionary<string, string?> inputs = ValidInputs();
        string root = TestRepositoryRoot.Find();
        string privateDirectory = Path.GetDirectoryName(inputs["Projects:SupportedReads:CertificatePath"])!;
        inputs["Dapr:Mtls:CertificateDirectory"] = Path.Combine(privateDirectory, "mtls");
        builder.Configuration.AddInMemoryCollection(inputs);
        string fixture = Path.Combine(root, "tests", "Hexalith.Projects.E2E.Fixtures", "Hexalith.Projects.E2E.Fixtures.csproj");
        SupportedProjectReadFixtureProfile.AddResources(builder, builder.AddDotnetProject("eventstore", fixture), builder.AddDotnetProject("tenants", fixture),
            builder.AddDotnetProject("projects", fixture), builder.AddDotnetProject("projects-workers", fixture), Path.Combine(root, "src", "Hexalith.Projects.AppHost", "DaprComponents"));
        var owned = DaprSelfHostedMtls.AddLocalApplicationInfrastructure(builder, root,
            Path.Combine(root, "src", "Hexalith.Projects.AppHost", "DaprComponents", "sentry.yaml"), inputs["Projects:SupportedReads:IsolationId"]!);
        _directories.Add(owned.RunDirectory);
        foreach (string file in new[] { "ca.crt", "issuer.crt", "issuer.key" }) File.WriteAllText(Path.Combine(owned.CertificateDirectory, file), "structural-" + file);
        builder.Resources.OfType<ContainerResource>().Select(resource => resource.Name).Order().ShouldBe(["dapr-placement-mtls", "dapr-scheduler-mtls", "dapr-sentry"]);
        DotnetProjectResource[] applications = builder.Resources.OfType<DotnetProjectResource>().Where(resource => resource.Annotations.OfType<DaprSidecarAnnotation>().Any()).ToArray();
        applications.Length.ShouldBe(6);
        foreach (DotnetProjectResource application in applications)
        {
            var sidecar = application.Annotations.OfType<DaprSidecarAnnotation>().Single().Sidecar;
            DaprSidecarOptions options = sidecar.Annotations.OfType<DaprSidecarOptionsAnnotation>().Single().Options;
            options.PlacementHostAddress.ShouldNotBe(inputs["Dapr:PlacementHostAddress"]);
            options.SchedulerHostAddress.ShouldNotBe(inputs["Dapr:SchedulerHostAddress"]);
            options.RuntimePath.ShouldNotBeNullOrWhiteSpace();
            var environment = await EnvironmentAsync(sidecar, builder.ExecutionContext);
            environment["NAMESPACE"].ShouldBe(inputs["Projects:SupportedReads:IsolationId"]);
            environment["DAPR_CONTROLPLANE_TRUST_DOMAIN"].ShouldBe("localhost");
            environment["DAPR_CONTROLPLANE_NAMESPACE"].ShouldBe("default");
            environment["DAPR_CERT_KEY"].ShouldBe("structural-issuer.key");
        }
    }

    /// <summary>Checks actual toolkit, canonical Platform native rewrite and startup subscriber ordering without starting processes.</summary>
    [Fact(Timeout = 30000)]
    public async Task SqliteOrderingObservesCanonicalNativeCommandRewriteAsync()
    {
        var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions { DisableDashboard = true, AllowUnsecuredTransport = true });
        builder.Environment.EnvironmentName = "Development";
        Dictionary<string, string?> inputs = ValidInputs();
        string root = TestRepositoryRoot.Find();
        string directory = Path.GetDirectoryName(inputs["Projects:SupportedReads:CertificatePath"])!;
        inputs["Dapr:Mtls:CertificateDirectory"] = Path.Combine(directory, "mtls");
        builder.Configuration.AddInMemoryCollection(inputs);
        builder.Configuration["DcpPublisher:CliPath"] = Path.Combine(directory, "model-only-dcp-not-started");
        builder.Configuration["DcpPublisher:DashboardPath"] = Path.Combine(directory, "model-only-dashboard-not-started");
        string modeledCli = Path.Combine(directory, "dapr");
        builder.AddDapr(options => options.DaprPath = modeledCli);
        string fixture = Path.Combine(root, "tests", "Hexalith.Projects.E2E.Fixtures", "Hexalith.Projects.E2E.Fixtures.csproj");
        SupportedProjectReadFixtureProfile.AddResources(builder, builder.AddDotnetProject("eventstore", fixture), builder.AddDotnetProject("tenants", fixture),
            builder.AddDotnetProject("projects", fixture), builder.AddDotnetProject("projects-workers", fixture), Path.Combine(root, "src", "Hexalith.Projects.AppHost", "DaprComponents"));
        string runtimeHome = Path.Combine(directory, "structural-runtime-not-executed");
        string nativePath = Path.Combine(runtimeHome, ".dapr", "bin", OperatingSystem.IsWindows() ? "daprd.exe" : "daprd");
        Directory.CreateDirectory(Path.GetDirectoryName(nativePath)!);
        await File.WriteAllTextAsync(nativePath, "structural placeholder; never executed", TestContext.Current.CancellationToken);
        var peers = new[] { "tenants", "eventstore", "projects", "projects-workers", "folders", "folders-workers" }.Select(name =>
            builder.CreateResourceBuilder(builder.Resources.OfType<DotnetProjectResource>().Single(resource => resource.Name == name))).ToArray();
        foreach (var peer in peers)
        {
            var sidecar = peer.Resource.Annotations.OfType<DaprSidecarAnnotation>().Single().Sidecar;
            var annotation = sidecar.Annotations.OfType<DaprSidecarOptionsAnnotation>().Single();
            sidecar.Annotations[sidecar.Annotations.IndexOf(annotation)] = new DaprSidecarOptionsAnnotation(annotation.Options with { RuntimePath = runtimeHome });
            foreach (var wait in peer.Resource.Annotations.OfType<WaitAnnotation>().Where(wait => wait.WaitType == WaitType.WaitUntilHealthy
                && peers.Any(selected => ReferenceEquals(selected.Resource, wait.Resource))).ToArray())
            { peer.Resource.Annotations.Remove(wait); peer.WaitForStart(builder.CreateResourceBuilder(wait.Resource)); }
        }
        var owned = DaprSelfHostedMtls.AddLocalApplicationInfrastructure(builder, root,
            Path.Combine(root, "src", "Hexalith.Projects.AppHost", "DaprComponents", "sentry.yaml"), inputs["Projects:SupportedReads:IsolationId"]!);
        _directories.Add(owned.RunDirectory);
        builder.AddEventStoreDevelopmentSqliteStartupOrdering(peers);
        await using var application = builder.Build();
        var eventing = application.Services.GetRequiredService<IDistributedApplicationEventing>();
        List<string> order = [];
        foreach (var subscriber in application.Services.GetServices<IDistributedApplicationEventingSubscriber>().Where(subscriber => subscriber.GetType().Name is
            "DaprDistributedApplicationLifecycleHook" or "DaprSelfHostedMtlsSubscriber" or "DevelopmentSqliteDiscoveryStartupSubscriber"))
        {
            string name = subscriber.GetType().Name;
            order.Add(name);
            if (name is "DaprSelfHostedMtlsSubscriber" or "DevelopmentSqliteDiscoveryStartupSubscriber")
                eventing.Subscribe<BeforeStartEvent>((startup, _) =>
                {
                    foreach (var peer in peers)
                    {
                        var actual = startup.Model.Resources.OfType<ExecutableResource>().Single(resource => resource.Name == peer.Resource.Name + "-dapr-cli");
                        string expected = name == "DaprSelfHostedMtlsSubscriber" ? modeledCli : nativePath;
                        actual.Annotations.OfType<ExecutableAnnotation>().Last().Command.ShouldBe(expected);
                        actual.Command.ShouldBe(expected);
                    }
                    return Task.CompletedTask;
                });
            await subscriber.SubscribeAsync(eventing, builder.ExecutionContext, TestContext.Current.CancellationToken);
        }
        order.ShouldBe(["DaprDistributedApplicationLifecycleHook", "DaprSelfHostedMtlsSubscriber", "DevelopmentSqliteDiscoveryStartupSubscriber"]);
        await eventing.PublishAsync(new BeforeStartEvent(application.Services, application.Services.GetRequiredService<DistributedApplicationModel>()), TestContext.Current.CancellationToken);
        TestContext.Current.TestOutputHelper!.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { SubscriberOrder = order, NativeRewrites = peers.Length }));
    }

#if SUPPORTED_PROJECT_READ_SOURCE
    /// <summary>Verifies that the distributed fixture enrolls compiled route-catalog owner assemblies for Projects, Tenants, and Folders.</summary>
    [Fact]
    public void SupportedProjectReadDevelopmentInfrastructureLoadsDeclaredCatalogOwners()
    {
        IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder();
        string root = TestRepositoryRoot.Find();
        string tenantsRoot = Path.Combine(root, "references", "Hexalith.Tenants");
        string siblingTenants = Path.GetFullPath(Path.Combine(root, "..", "Hexalith.Tenants"));
        if (!File.Exists(Path.Combine(tenantsRoot, "src", "Hexalith.Tenants", "Hexalith.Tenants.csproj"))
            && File.Exists(Path.Combine(siblingTenants, "src", "Hexalith.Tenants", "Hexalith.Tenants.csproj")))
        {
            tenantsRoot = siblingTenants;
        }

        string foldersRoot = Path.Combine(root, "references", "Hexalith.Folders");
        string siblingFolders = Path.GetFullPath(Path.Combine(root, "..", "Hexalith.Folders"));
        if (!File.Exists(Path.Combine(foldersRoot, "src", "Hexalith.Folders.Server", "Hexalith.Folders.Server.csproj"))
            && File.Exists(Path.Combine(siblingFolders, "src", "Hexalith.Folders.Server", "Hexalith.Folders.Server.csproj")))
        {
            foldersRoot = siblingFolders;
        }

        var projects = builder.AddDotnetProject("projects", Path.Combine(root, "src", "Hexalith.Projects.Server", "Hexalith.Projects.Server.csproj"));
        var tenants = builder.AddDotnetProject("tenants", Path.Combine(tenantsRoot, "src", "Hexalith.Tenants", "Hexalith.Tenants.csproj"));
        var folders = builder.AddDotnetProject("folders", Path.Combine(foldersRoot, "src", "Hexalith.Folders.Server", "Hexalith.Folders.Server.csproj"));

        DevelopmentRouteCatalogOwner<DotnetProjectResource>[] owners =
            SupportedProjectReadDevelopmentInfrastructure.LoadCatalogOwners(projects, tenants, folders);
        owners.Select(owner => owner.Project.Resource.Name).ShouldBe(["projects", "tenants", "folders"]);
        foreach (DevelopmentRouteCatalogOwner<DotnetProjectResource> owner in owners)
        {
            var routes = Hexalith.EventStore.ServiceDefaults.Routing.CompiledRouteCatalogDeclarations.Read([owner.Contracts]);
            routes.Count.ShouldBeGreaterThan(0);
        }
    }
#endif

    private Dictionary<string, string?> ValidInputs()
    {
        string directory = Directory.CreateTempSubdirectory("supported-read-topology-").FullName;
        _directories.Add(directory);
        string existing = Path.Combine(directory, "public-placeholder");
        File.WriteAllText(existing, "structural placeholder");
        string discovery = Path.Combine(directory, "discovery.json");
        string invocations = Directory.CreateDirectory(Path.Combine(directory, "catalog-invocations")).FullName;
        string ownerSource = Directory.CreateDirectory(Path.Combine(directory, "owner-source-reads")).FullName;
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(ownerSource, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(invocations, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        File.WriteAllText(discovery, System.Text.Json.JsonSerializer.Serialize(new
        {
            spec = new { nameResolution = new { component = "sqlite", version = "v1", configuration = new { connectionString = Path.Combine(directory, "registry.sqlite") } } },
        }));
        string foldersRoot = Path.Combine(TestRepositoryRoot.Find(), "references", "Hexalith.Folders");
        string siblingFolders = Path.GetFullPath(Path.Combine(TestRepositoryRoot.Find(), "..", "Hexalith.Folders"));
        if (!File.Exists(Path.Combine(foldersRoot, "src", "Hexalith.Folders.Server", "Hexalith.Folders.Server.csproj"))
            && File.Exists(Path.Combine(siblingFolders, "src", "Hexalith.Folders.Server", "Hexalith.Folders.Server.csproj"))) foldersRoot = siblingFolders;
        Dictionary<string, string?> inputs = new()
        {
            ["HexalithFoldersRoot"] = foldersRoot,
            ["EnableKeycloak"] = "false", ["KeycloakPersistent"] = "false", ["Projects:E2E:LiveFixtures"] = "false",
            ["Dapr:RedisHost"] = "127.0.0.1:56379", ["Dapr:PlacementHostAddress"] = "127.0.0.1:55005", ["Dapr:SchedulerHostAddress"] = "127.0.0.1:55006",
            ["Projects:SupportedReads:IsolationId"] = "reads-1234567890abcdef", ["Projects:SupportedReads:UserIssuer"] = "https://127.0.0.1:54321/users",
            ["Projects:SupportedReads:CertificatePath"] = existing, ["Projects:SupportedReads:TrustBundle"] = existing,
            ["Projects:SupportedReads:DiscoveryConfiguration"] = discovery,
            ["Projects:SupportedReads:InvocationDirectory"] = invocations,
            ["Projects:SupportedReads:OwnerSourceReadDirectory"] = ownerSource,
            ["Projects:SupportedReads:CatalogDigestKey"] = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),
            ["Projects:SupportedReads:Tenant"] = "fixture-tenant", ["Projects:SupportedReads:ForeignTenant"] = "fixture-foreign",
        };
        foreach (string key in new[] { "CertificatePassword", "EventStoreSecret", "ProjectsSecret", "OwnerPrivateKey", "OwnerPublicKey", "ReceiptKey", "ChannelToken", "TenantsSecret", "TenantOwnerPrivateKey", "TenantOwnerPublicKey", "BootstrapPassword", "FoldersSecret", "FolderOwnerPrivateKey", "FolderOwnerPublicKey", "FolderScanPrivateKey", "FolderScanPublicKey", "FolderWorkersSecret", "FolderWorkerPrivateKey", "FolderWorkerPublicKey", "FolderWorkerScanPrivateKey", "FolderWorkerScanPublicKey" })
            inputs["Projects:SupportedReads:" + key] = "synthetic-structural-placeholder";
        return inputs;
    }

    /// <summary>Removes each test-owned structural configuration directory.</summary>
    public void Dispose()
    {
        foreach (string directory in _directories)
        {
            OrdinaryRunModeCompositionTests.DeleteFixtureDaprWorkspace(directory);
            Directory.Delete(directory, recursive: true);
        }
    }

    private static async Task<IReadOnlyDictionary<string, object>> EnvironmentAsync(IResource resource, DistributedApplicationExecutionContext execution)
    {
        var context = new EnvironmentCallbackContext(execution, resource, new Dictionary<string, object>(), TestContext.Current.CancellationToken);
        foreach (EnvironmentCallbackAnnotation annotation in resource.Annotations.OfType<EnvironmentCallbackAnnotation>())
            await annotation.Callback(context).ConfigureAwait(true);
        return context.EnvironmentVariables;
    }
}
