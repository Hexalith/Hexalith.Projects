extern alias PackageFixtureHost;

namespace Hexalith.Projects.Integration.Tests;

using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;

#if !DEBUG
using System.Reflection;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using global::Aspire.Hosting.Dotnet;
using global::Aspire.Hosting.Testing;

using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ServiceDefaults.Routing;
#endif

using Hexalith.Projects.PackageFixtures;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Streams;

using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Configuration;
using PackageHost = PackageFixtureHost::Hexalith.Projects.PackageFixtures.AppHost;

using Shouldly;

using Xunit;

/// <summary>Preflights private credentials, public-user surfaces, and package composition without starting AppHost resources or containers.</summary>
public sealed class PackageCredentialMatrixTests
{
    /// <summary>Runs native input preparation, real local HTTPS/OIDC issuance, signature checks, token selection and owned cleanup.</summary>
    [Fact]
    public async Task NativeAuthorityPreservesBootstrapAndReaderIdentitiesAndSeparateWorkloadTrust()
    {
        FixtureScratch scratch = CreateOfflineScratch(actualOwners: true);
        string directory = scratch.Directory;
        await using (scratch.ConfigureAwait(true))
        {
            FixtureInputs inputs = new(scratch, TestRepositoryRoot.Find(), true, "main");
            await using var inputCleanup = inputs.ConfigureAwait(true);
            await inputs.PrepareAsync(TestContext.Current.CancellationToken);
            inputs.NativeCredentials.ShouldBeTrue();
            using RSA user = RSA.Create();
            user.ImportFromPem(await File.ReadAllTextAsync(scratch.File("native-user.pem"), TestContext.Current.CancellationToken));
            using JsonDocument configuration = JsonDocument.Parse(await File.ReadAllBytesAsync(scratch.File("configuration.json"), TestContext.Current.CancellationToken));
            JsonElement settings = configuration.RootElement.GetProperty("Projects").GetProperty("PackageFixtures");
            user.ExportSubjectPublicKeyInfo().ShouldNotBe(Convert.FromBase64String(settings.GetProperty("OwnerPublicKey").GetString()!));
            HashSet<string> proofKeys = new(StringComparer.Ordinal);
            foreach (string prefix in new[] { "FolderOwner", "FolderScan", "FolderWorker", "FolderWorkerScan" })
            {
                using RSA proof = RSA.Create();
                proof.ImportPkcs8PrivateKey(Convert.FromBase64String(settings.GetProperty(prefix + "PrivateKey").GetString()!), out _);
                byte[] actualPublic = proof.ExportSubjectPublicKeyInfo();
                actualPublic.AsSpan().SequenceEqual(Convert.FromBase64String(settings.GetProperty(prefix + "PublicKey").GetString()!)).ShouldBeTrue();
                actualPublic.AsSpan().SequenceEqual(user.ExportSubjectPublicKeyInfo()).ShouldBeFalse();
                proofKeys.Add(Convert.ToHexString(SHA256.HashData(actualPublic))).ShouldBeTrue();
            }
            (settings.GetProperty("FoldersSecret").GetString() == settings.GetProperty("FolderWorkersSecret").GetString()).ShouldBeFalse();
            IConfiguration complete = new ConfigurationBuilder().AddJsonFile(scratch.File("configuration.json")).Build();
            PackageHost.PackageActualOwnerComposition.Validate(complete);
            foreach (string missing in new[] { "FolderScanPrivateKey", "FolderScanPublicKey", "FolderWorkerPrivateKey", "FolderWorkerPublicKey", "FolderWorkerScanPrivateKey", "FolderWorkerScanPublicKey", "FolderWorkersSecret" })
            {
                IConfiguration incomplete = new ConfigurationBuilder().AddJsonFile(scratch.File("configuration.json"))
                    .AddInMemoryCollection(new Dictionary<string, string?> { ["Projects:PackageFixtures:" + missing] = null }).Build();
                Should.Throw<InvalidOperationException>(() => PackageHost.PackageActualOwnerComposition.Validate(incomplete)).Message.ShouldContain(missing);
            }
            foreach (Dictionary<string, string?> invalidProof in new[]
            {
                new Dictionary<string, string?> { ["FolderScanPrivateKey"] = "malformed" },
                new Dictionary<string, string?> { ["FolderScanPublicKey"] = settings.GetProperty("FolderWorkerPublicKey").GetString() },
                new Dictionary<string, string?> { ["FolderScanPrivateKey"] = settings.GetProperty("FolderOwnerPrivateKey").GetString(), ["FolderScanPublicKey"] = settings.GetProperty("FolderOwnerPublicKey").GetString() },
                new Dictionary<string, string?> { ["FolderWorkersSecret"] = settings.GetProperty("FoldersSecret").GetString() },
            })
            {
                IConfiguration refusedProof = new ConfigurationBuilder().AddJsonFile(scratch.File("configuration.json"))
                    .AddInMemoryCollection(invalidProof.ToDictionary(pair => "Projects:PackageFixtures:" + pair.Key, pair => pair.Value)).Build();
                Should.Throw<InvalidOperationException>(() => PackageHost.PackageActualOwnerComposition.Validate(refusedProof));
            }
            string scanPrivate = settings.GetProperty("FolderScanPrivateKey").GetString()!;
            string scanPublic = settings.GetProperty("FolderScanPublicKey").GetString()!;
            string readPrivate = settings.GetProperty("FolderOwnerPrivateKey").GetString()!;
            string readPublic = settings.GetProperty("FolderOwnerPublicKey").GetString()!;
            scanPublic.ShouldNotBe(readPublic);
            string workersPublic = settings.GetProperty("FolderWorkerScanPublicKey").GetString()!;
            workersPublic.ShouldNotBe(scanPublic);
            workersPublic.ShouldNotBe(readPublic);
            StreamReadRequest scanRequest = new(inputs.Tenant, "folders", "synthetic-folder", ToSequence: 1) { RequireNativeProof = true };
            DateTimeOffset now = DateTimeOffset.UtcNow;
            string scanProof = BoundNativeSourceScanProof.Issue(scanRequest, "folders", scanPrivate, now);
            BoundNativeSourceScanProof.Verify(scanProof, scanRequest, "folders", scanPublic, now).ShouldBeTrue();
            BoundNativeSourceScanProof.Verify(scanProof, scanRequest, "folders", readPublic, now).ShouldBeFalse();
            BoundNativeSourceScanProof.Verify(scanProof, scanRequest, "folders", workersPublic, now).ShouldBeFalse();
            BoundNativeSourceScanProof.Verify(scanProof, scanRequest with { Tenant = inputs.ForeignTenant }, "folders", scanPublic, now).ShouldBeFalse();
            BoundNativeSourceScanProof.Verify(scanProof, scanRequest with { Domain = "projects" }, "folders", scanPublic, now).ShouldBeFalse();
            BoundNativeSourceScanProof.Verify(scanProof, scanRequest, "projects", scanPublic, now).ShouldBeFalse();
            string readProof = BoundStreamReadProof.Issue(scanRequest, "folders", readPrivate, now);
            BoundNativeSourceScanProof.Verify(readProof, scanRequest, "folders", scanPublic, now).ShouldBeFalse();
            Dictionary<string, string> browser = new()
            {
                ["TenantToken"] = inputs.ReaderTokens["actor-1"], ["ForeignToken"] = inputs.ReaderTokens["foreign-actor"],
                ["TenantBootstrapToken"] = inputs.Tokens["actor-1"], ["ForeignBootstrapToken"] = inputs.Tokens["foreign-actor"],
            };
            JsonElement selection = JsonSerializer.SerializeToElement(browser);
            JwtSecurityTokenHandler handler = new();
            foreach ((string username, string tenant) in new[] { ("actor-1", inputs.Tenant), ("foreign-actor", inputs.ForeignTenant) })
                foreach (bool administrator in new[] { false, true })
                {
                    string encoded = PackageReadFixture.BrowserHumanToken(selection, tenant, inputs.ForeignTenant, administrator);
                    encoded.ShouldBe((administrator ? inputs.Tokens : inputs.ReaderTokens)[username]);
                    _ = handler.ValidateToken(encoded, new TokenValidationParameters
                    {
                        ValidIssuer = inputs.Authority, ValidAudience = "supported-read-users", IssuerSigningKey = new RsaSecurityKey(user),
                        ValidateIssuer = true, ValidateAudience = true, ValidateLifetime = true, ValidateIssuerSigningKey = true,
                    }, out SecurityToken validated);
                    JwtSecurityToken token = (JwtSecurityToken)validated;
                    token.Subject.ShouldBe(inputs.Subjects[username]);
                    token.Claims.Where(claim => claim.Type == "eventstore:tenant").Select(claim => claim.Value).ShouldBe([tenant]);
                    token.Claims.Single(claim => claim.Type == "tenant_id").Value.ShouldBe(tenant);
                    token.Claims.Single(claim => claim.Type == "azp").Value.ShouldBe("operator-web");
                    token.Claims.Single(claim => claim.Type == "eventstore:surface").Value.ShouldBe("ui");
                    token.Claims.Single(claim => claim.Type == "projects:role").Value.ShouldBe("TenantProjectAdministrator");
                    token.Payload["client_id"].ShouldBe(administrator ? "supported-read-bootstrap" : "supported-read-reader");
                    token.Claims.Any(claim => claim.Type == "global_admin" && claim.Value == "true").ShouldBe(administrator);
                    using JsonDocument payload = JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(token.RawPayload));
                    payload.RootElement.TryGetProperty("global_admin", out JsonElement grant).ShouldBe(administrator);
                    if (administrator) grant.ValueKind.ShouldBe(JsonValueKind.True);
                    foreach (string permission in new[] { "command:submit", "query:read", "projects:read", "projects:list", "tenants:refresh-access" })
                        token.Claims.ShouldContain(claim => claim.Type == "eventstore:permission" && claim.Value == permission);
                    token.Claims.ShouldNotContain(claim => claim.Value == "system");
                }
            using HttpClient http = inputs.CreateHttpClient();
            using HttpResponseMessage metadata = await http.GetAsync(inputs.Authority + "/.well-known/openid-configuration", TestContext.Current.CancellationToken);
            metadata.StatusCode.ShouldBe(HttpStatusCode.OK);
            using JsonDocument discovery = JsonDocument.Parse(await metadata.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
            discovery.RootElement.GetProperty("issuer").GetString().ShouldBe(inputs.Authority);
            using HttpResponseMessage jwks = await http.GetAsync(discovery.RootElement.GetProperty("jwks_uri").GetString(), TestContext.Current.CancellationToken);
            jwks.StatusCode.ShouldBe(HttpStatusCode.OK);
            using FormUrlEncodedContent invalid = new(new Dictionary<string, string>
            {
                ["grant_type"] = "password", ["client_id"] = "supported-read-reader", ["username"] = "actor-1", ["password"] = "invalid",
            });
            using HttpResponseMessage refused = await http.PostAsync(inputs.Authority + "/protocol/openid-connect/token", invalid, TestContext.Current.CancellationToken);
            refused.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }
        Directory.Exists(directory).ShouldBeFalse();
    }

#if !DEBUG
    /// <summary>Resolves the real package AppHost model in both modes without launching its resources.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PackageAppHostScopesHumanAuthorityReceiptSigningKeyAsync(bool actualOwners)
    {
        FixtureScratch scratch = CreateOfflineScratch(actualOwners);
        await using var scratchCleanup = scratch.ConfigureAwait(true);
        FixtureInputs inputs = new(scratch, TestRepositoryRoot.Find(), actualOwners, "main");
        await using var inputCleanup = inputs.ConfigureAwait(true);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await inputs.PrepareAsync(cancellationToken);
        string configurationFile = scratch.File("configuration.json");
        using JsonDocument configuration = JsonDocument.Parse(await File.ReadAllBytesAsync(configurationFile, cancellationToken));
        string expectedKey = configuration.RootElement.GetProperty("Projects").GetProperty("PackageFixtures").GetProperty("ReceiptKey").GetString()!;
        try
        {
            var builder = await CreateOfflineAppHostAsync(configurationFile, cancellationToken).ConfigureAwait(true);
            await using var lifetime = builder.ConfigureAwait(true);
            DotnetProjectResource folders = builder.Resources.OfType<DotnetProjectResource>().Single(resource => resource.Name == "folders");
            Path.GetFileName(folders.GetProjectMetadata().ProjectPath)
                .ShouldBe(actualOwners ? "Hexalith.Folders.Server.csproj" : "Hexalith.Projects.E2E.Fixtures.csproj");
            await OrdinaryRunModeCompositionTests.VerifyHumanAuthorityReceiptKeyScopeAsync(builder, expectedKey, foldersVerify: actualOwners);
        }
        finally
        {
            OrdinaryRunModeCompositionTests.DeleteFixtureDaprWorkspace(scratch.Directory);
        }
    }

    /// <summary>The actual package composition binds Folders Contracts and a separate adapter to the gateway.</summary>
    [Fact]
    public async Task ActualOwnerPackageAppHostEnrollsFoldersContractsAndAdaptersAsync()
    {
        const string bootstrap = "EventStore__RouteCatalog__DevelopmentBootstrap__";
        const string owners = bootstrap + "OwnerAssemblies__";
        const string adapters = bootstrap + "AdapterAssemblies__";
        FixtureScratch scratch = new(actualOwners: true, docker: static (arguments, cancellationToken) =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return arguments[0] == "ps" ? Task.FromResult(string.Empty)
                : throw new InvalidOperationException("The package model test must not start or adopt any containers.");
        });
        await using var scratchCleanup = scratch.ConfigureAwait(true);
        FixtureInputs inputs = new(scratch, TestRepositoryRoot.Find(), true, "main");
        await using var inputCleanup = inputs.ConfigureAwait(true);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        CancellationToken cancellationToken = timeout.Token;
        await inputs.PrepareOfflineActualOwnerModelAsync(cancellationToken).ConfigureAwait(true);

        try
        {
            var builder = await CreateOfflineAppHostAsync(scratch.File("configuration.json"), cancellationToken).ConfigureAwait(true);
            await using var lifetime = builder.ConfigureAwait(true);
            DotnetProjectResource gateway = builder.Resources.OfType<DotnetProjectResource>().Single(resource => resource.Name == "eventstore");
            DotnetProjectResource folders = builder.Resources.OfType<DotnetProjectResource>().Single(resource => resource.Name == "folders");
            var environment = new EnvironmentCallbackContext(builder.ExecutionContext, gateway, new Dictionary<string, object>(), cancellationToken);
            foreach (EnvironmentCallbackAnnotation annotation in gateway.Annotations.OfType<EnvironmentCallbackAnnotation>())
            {
                await annotation.Callback(environment).WaitAsync(cancellationToken).ConfigureAwait(true);
            }

            var variables = environment.EnvironmentVariables;
            variables["Authentication__BoundOwnerQuery__AllowedQueries__projects"].ShouldBeOfType<string>()
                .ShouldBe("folders:Hexalith.Folders.Queries.AuthorizeFolderRead.v1");
            var foldersOwner = variables.Where(variable => variable.Key.StartsWith(owners, StringComparison.Ordinal)
                    && variable.Value is string path && Path.GetFileName(path) == "Hexalith.Folders.Contracts.dll")
                .ShouldHaveSingleItem();
            string contractsPath = foldersOwner.Value.ShouldBeOfType<string>();
            string adaptersPath = variables[adapters + foldersOwner.Key[owners.Length..]].ShouldBeOfType<string>();
            string ownerOutput = Path.GetDirectoryName(contractsPath)!;
            string releaseRoot = Path.Combine(Path.GetDirectoryName(folders.GetProjectMetadata().ProjectPath)!, "bin", "Release");
            Path.GetFullPath(contractsPath).ShouldStartWith(Path.GetFullPath(releaseRoot) + Path.DirectorySeparatorChar);
            adaptersPath.ShouldBe(Path.Combine(ownerOutput, "Hexalith.Folders.EventStoreExtensions.dll"));

            var loadContext = new PackageHost.PackageOwnerLoadContext(Path.Combine(ownerOutput, "Hexalith.Folders.Server.dll"));
            Assembly contracts = loadContext.LoadOwner(contractsPath);
            Assembly adapterAssembly = loadContext.LoadOwner(adaptersPath);
            adapterAssembly.GetCustomAttributes<RouteCatalogAdapterSourceAttribute>().ShouldHaveSingleItem();
            IReadOnlyList<RouteContractDeclaration> declarations = CompiledRouteCatalogDeclarations.Read([contracts]);
            declarations.ShouldNotBeEmpty();

            string catalogPath = variables[bootstrap + "CatalogPath"].ShouldBeOfType<string>();
            string rootDigest = variables[bootstrap + "RootDigest"].ShouldBeOfType<string>();
            var snapshot = new CommittedRouteCatalogSnapshot(
                await File.ReadAllBytesAsync(catalogPath, cancellationToken).ConfigureAwait(true), rootDigest, epoch: 1);
            snapshot.Envelope.Declarations.Where(declaration => declaration.Domain == "folders")
                .Select(RouteCatalogCodec.ComputeDeclarationDigest).Order(StringComparer.Ordinal)
                .ShouldBe(declarations.Select(RouteCatalogCodec.ComputeDeclarationDigest).Order(StringComparer.Ordinal));
            foreach (RouteContractDeclaration expected in declarations)
            {
                string discriminator = (expected.Kind == "projection" ? expected.ProjectionType : expected.MessageType).ShouldNotBeNull();
                discriminator.ShouldNotBe("*", expected.RouteId);
                (RouteContractDeclaration resolved, RouteCatalogEntry target) = snapshot.Resolve(expected.Kind, inputs.Tenant, expected.Domain, discriminator);
                resolved.RouteId.ShouldBe(expected.RouteId);
                target.AppId.ShouldBe(folders.Name, expected.RouteId);
                string receiverMethod = expected.Kind switch
                {
                    "command" => "process",
                    "query" => "query",
                    "projection" when expected.ProjectionType == "folders" => "project",
                    "projection" when expected.ProjectionType == "operational-status" => "project/v2",
                    _ => throw new InvalidOperationException("The published Folders declaration has no expected receiver method: " + expected.RouteId),
                };
                target.Method.ShouldBe(receiverMethod, expected.RouteId);
            }
        }
        finally
        {
            OrdinaryRunModeCompositionTests.DeleteFixtureDaprWorkspace(scratch.Directory);
        }
    }

    private static Task<IDistributedApplicationTestingBuilder> CreateOfflineAppHostAsync(string configurationFile, CancellationToken cancellationToken)
    {
        Type entryPoint = typeof(PackageHost.PackageActualOwnerComposition).Assembly.GetType("Program", throwOnError: true)!;
        return DistributedApplicationTestingBuilder.CreateAsync(entryPoint, [], (_, settings) =>
        {
            settings.EnvironmentName = "Development";
            settings.DisableDefaults = true;
            settings.Configuration ??= new ConfigurationManager();
            settings.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [PackageHost.PackageCompatibilityComposition.EnabledConfigurationKey] = "true",
                [PackageHost.PackageActualOwnerComposition.ConfigurationFileKey] = configurationFile,
            });
        }, cancellationToken);
    }
#endif

    /// <summary>Agent, ordinary operator, inspected operator and quarantine administrator keep the original principal and distinct grants.</summary>
    [Theory]
    [InlineData(true, false, false, "agent", "ProjectUser")]
    [InlineData(false, false, false, "ui", "TenantOperator")]
    [InlineData(false, true, false, "ui", "TenantOperator")]
    [InlineData(false, true, true, "ui", "TenantProjectAdministrator")]
    [InlineData(false, false, true, "ui", "TenantProjectAdministrator")]
    public void NativeUserSurfacesPreservePrincipalAndInspectionPermission(bool chatbot, bool inspect, bool projectAdministrator,
        string surface, string role)
    {
        List<Claim> claims = PackageReadFixture.HumanClaims("primary", "foreign", chatbot, inspect, projectAdministrator: projectAdministrator);
        claims.Single(claim => claim.Type == "sub").Value.ShouldBe("actor-1");
        claims.Single(claim => claim.Type == "eventstore:surface").Value.ShouldBe(surface);
        claims.Single(claim => claim.Type == "azp").Value.ShouldBe(chatbot ? "chatbot" : "operator-web");
        claims.Single(claim => claim.Type == "client_id").Value.ShouldBe("issuing-client");
        claims.Single(claim => claim.Type == "projects:role").Value.ShouldBe(role);
        claims.Any(claim => claim.Type == "eventstore:permission" && claim.Value == "projects:inspect_descriptive_metadata").ShouldBe(inspect);
        claims.ShouldNotContain(claim => claim.Type == "global_admin" || claim.Type == "is_global_admin");
        claims.Where(claim => claim.Type == "eventstore:tenant").Select(claim => claim.Value).ShouldBe(["primary"]);
    }

    /// <summary>Foreign denial reaches coarse transport admission as the original primary actor with no foreign membership claim.</summary>
    [Fact]
    public void ForeignCoarseGrantDoesNotChangeActorOrPublicTenantIdentity()
    {
        List<Claim> claims = PackageReadFixture.HumanClaims("primary", "foreign", foreignTransportGrant: true);
        claims.Where(claim => claim.Type == "eventstore:tenant").Select(claim => claim.Value).ShouldBe(["primary", "foreign"]);
        claims.Single(claim => claim.Type == "sub").Value.ShouldBe("actor-1");
        claims.Single(claim => claim.Type == "tenant_id").Value.ShouldBe("primary");
        claims.ShouldNotContain(claim => claim.Value == "system" || claim.Value == "foreign-actor");
        List<Claim> administrator = PackageReadFixture.HumanClaims("primary", "foreign", chatbot: false, administrator: true);
        administrator.ShouldContain(claim => claim.Type == "global_admin" && claim.Value == "true");
        administrator.Single(claim => claim.Type == "global_admin").ValueType.ShouldBe(ClaimValueTypes.Boolean);
        new JwtPayload(administrator)["global_admin"].ShouldBe(true);
        administrator.ShouldContain(claim => claim.Type == "eventstore:permission" && claim.Value == "tenants:create");
        administrator.Where(claim => claim.Type == "eventstore:tenant").Select(claim => claim.Value).ShouldBe(["primary"]);
    }

    private static FixtureScratch CreateOfflineScratch(bool actualOwners)
    {
        string? isolation = null;
        async Task<string> DockerAsync(string[] arguments, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            switch (arguments[0])
            {
                case "create":
                    string id = new('a', 64);
                    string file = arguments[Array.IndexOf(arguments, "--cidfile") + 1];
                    await File.WriteAllTextAsync(file, id, cancellation).ConfigureAwait(true);
                    return id;
                case "inspect": return arguments.Contains("{{json .NetworkSettings.Ports}}", StringComparer.Ordinal)
                    ? "{\"6379/tcp\":[{\"HostIp\":\"127.0.0.1\",\"HostPort\":\"43190\"}]}"
                    : JsonSerializer.Serialize(new Dictionary<string, string> { ["hexalith.projects-package-fixtures"] = isolation! });
                case "start": case "rm": case "ps": return string.Empty;
                default: throw new InvalidOperationException("The offline package tests may not start a product backend.");
            }
        }
        FixtureScratch scratch = new(actualOwners, DockerAsync);
        isolation = scratch.Isolation;
        return scratch;
    }
}
