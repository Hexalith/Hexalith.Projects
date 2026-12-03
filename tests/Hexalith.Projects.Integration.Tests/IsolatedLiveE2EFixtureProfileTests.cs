// <copyright file="IsolatedLiveE2EFixtureProfileTests.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Integration.Tests;

using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

using global::Aspire.Hosting.ApplicationModel;

using CommunityToolkit.Aspire.Hosting.Dapr;

using Hexalith.Projects.AppHost;
using Hexalith.Projects.Aspire;
using Hexalith.Projects.Server.Projections.ConversationStartSetup;

using Microsoft.Extensions.Configuration;

using Shouldly;

using Xunit;

/// <summary>Exercises admission independently of Aspire startup or shared infrastructure.</summary>
public sealed class IsolatedLiveE2EFixtureProfileTests : IDisposable
{
    private const string Prefix = "Projects:IsolatedLiveFixtures:";
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "isolated-profile-" + Guid.NewGuid().ToString("N"));
    private readonly Dictionary<string, string?> _values;

    /// <summary>Creates only private disposable trust and discovery inputs.</summary>
    public IsolatedLiveE2EFixtureProfileTests()
    {
        _ = Directory.CreateDirectory(_directory);
        _values = new()
        {
            ["EnableKeycloak"] = "false",
            ["KeycloakPersistent"] = "false",
            [Prefix + "IsolationId"] = "fixtures-0123456789abcdef01234567",
            [Prefix + "UserIssuer"] = "https://127.0.0.1:12345/realms/fixture",
            ["Dapr:RedisHost"] = "127.0.0.1:12346",
        };
        foreach (string key in new[] { "CertificatePath", "TrustBundle", "DiscoveryConfiguration" })
        {
            string path = Path.Combine(_directory, key + ".json");
            File.WriteAllText(path, key == "DiscoveryConfiguration"
                ? JsonSerializer.Serialize(new { spec = new { nameResolution = new { component = "sqlite", version = "v1",
                    configuration = new { connectionString = Path.Combine(_directory, "discovery.sqlite") } } } })
                : "private-test-input");
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            _values[Prefix + key] = path;
        }
        foreach (string key in new[] { "CertificatePassword", "CatalogDigestKey", "EventStoreSecret", "ProjectsSecret", "TenantsSecret",
            "OwnerPrivateKey", "OwnerPublicKey", "TenantOwnerPrivateKey", "TenantOwnerPublicKey", "ReceiptKey", "BootstrapPassword",
            "Tenant", "ForeignTenant", "Browser:PrimaryActor", "Browser:ClientSecret" })
            _values[Prefix + key] = "private-test-value";
    }

    /// <summary>Accepts a fresh private profile with the SDK's exact explicit disable value.</summary>
    [Theory]
    [InlineData("false")]
    [InlineData("FALSE")]
    public void ShouldAcceptExplicitPrivateConfiguration(string security)
    {
        _values["EnableKeycloak"] = security;
        IsolatedLiveE2EFixtureProfile.Validate(Configuration());
    }

    /// <summary>Rejects absent, enabled, malformed and SDK-incompatible padded disable values.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("true")]
    [InlineData(" false ")]
    [InlineData("invalid")]
    public void ShouldRequireExactExplicitOrdinarySecurityDisable(string? security)
    {
        _values["EnableKeycloak"] = security;
        Should.Throw<InvalidOperationException>(() => IsolatedLiveE2EFixtureProfile.Validate(Configuration()));
    }

    /// <summary>Rejects shared Redis and mixed security/owner profiles.</summary>
    [Theory]
    [InlineData("Dapr:RedisHost", "127.0.0.1:6379")]
    [InlineData("Dapr:RedisHost", "192.0.2.1:12346")]
    [InlineData("Projects:SupportedReads:Enabled", "true")]
    [InlineData("KeycloakPersistent", "true")]
    public void ShouldRejectSharedOrMixedConfiguration(string key, string value)
    {
        _values[key] = value;
        Should.Throw<InvalidOperationException>(() => IsolatedLiveE2EFixtureProfile.Validate(Configuration()));
    }

    /// <summary>Rejects a discovery registry which already has an owner.</summary>
    [Fact]
    public void ShouldRejectReusedDiscovery()
    {
        File.WriteAllText(Path.Combine(_directory, "discovery.sqlite"), "already-owned");
        Should.Throw<InvalidOperationException>(() => IsolatedLiveE2EFixtureProfile.Validate(Configuration()));
    }

#if SUPPORTED_PROJECT_READ_SOURCE
    /// <summary>Checks callback grants, receipt-key scope and Conversation-start store ownership in the isolated compatibility AppHost.</summary>
    [Fact]
    public async Task IsolatedAppHostComposesManifestCallbackGrantsAsync()
    {
        string discoveryPath = _values[Prefix + "DiscoveryConfiguration"]!;
        _values[Prefix + "ConfigurationFile"] = OrdinaryRunModeCompositionTests.CreateFixtureConfiguration(discoveryPath);

        string artifacts = Path.Combine(_directory, "artifacts");
        var testOutput = new DirectoryInfo(AppContext.BaseDirectory);
        DirectoryInfo? artifactsBin = testOutput.Parent is { Name: "Hexalith.Projects.Integration.Tests", Parent: { } bin } ? bin : null;
        foreach ((string projectPath, string[] assemblies) in new (string, string[])[]
        {
            (new global::Projects.Hexalith_Projects_Server().ProjectPath, ["Hexalith.Projects.Contracts.dll", "Hexalith.Projects.EventStoreExtensions.dll"]),
            (new global::Projects.Hexalith_Tenants().ProjectPath, ["Hexalith.Tenants.Contracts.dll", "Hexalith.Tenants.Server.dll"]),
        })
        {
            string owner = Path.GetFileNameWithoutExtension(projectPath);
            string ownerOutput = artifactsBin is not null
                ? Path.Combine(artifactsBin.FullName, owner, testOutput.Name)
                : Path.Combine(Path.GetDirectoryName(projectPath)!, "bin", "Debug", "net11.0");
            string output = Directory.CreateDirectory(Path.Combine(artifacts, "bin", owner, "debug")).FullName;
            foreach (string assembly in assemblies)
            {
                string selected = Path.Combine(ownerOutput, assembly);
                // This AppHost loads into the default context. Keep its shared assembly location alive for the other models.
                _ = Assembly.LoadFrom(selected);
                File.Copy(selected, Path.Combine(output, assembly));
            }
        }
        _values[IsolatedLiveE2EFixtureProfile.EnabledConfigurationKey] = "true";
        _values[Prefix + "CatalogDigestKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        _values[Prefix + "Artifacts"] = artifacts;
        _values[Prefix + "Browser:TokenEndpoint"] = "https://127.0.0.1:12345/realms/fixture/protocol/openid-connect/token";
        _values[Prefix + "OwnerSourceReadDirectory"] = Directory.CreateDirectory(Path.Combine(_directory, "owner-source-reads")).FullName;
        _values["Dapr:PlacementHostAddress"] = "127.0.0.1:12347";
        _values["Dapr:SchedulerHostAddress"] = "127.0.0.1:12348";

        var builder = await OrdinaryRunModeCompositionTests.CreateAsync(_values).ConfigureAwait(true);
        await using var lifetime = builder.ConfigureAwait(true);

        await OrdinaryRunModeCompositionTests.VerifyProjectsCallbackGrantsAsync(builder).ConfigureAwait(true);
        await OrdinaryRunModeCompositionTests.VerifyHumanAuthorityReceiptKeyScopeAsync(builder, _values[Prefix + "ReceiptKey"]!).ConfigureAwait(true);

        IDaprComponentResource store = builder.Resources.OfType<IDaprComponentResource>()
            .Where(resource => resource.Name == ConversationStartSetupProjectionHandler.StoreName).ShouldHaveSingleItem();
        store.Type.ShouldBe("state.redis");
        builder.Resources.Where(resource => resource.Annotations.OfType<DaprSidecarAnnotation>()
            .SelectMany(annotation => annotation.Sidecar.Annotations.OfType<DaprComponentReferenceAnnotation>())
            .Any(reference => ReferenceEquals(reference.Component, store)))
            .ShouldHaveSingleItem().Name.ShouldBe(ProjectsAspireModule.ProjectsAppId);
    }
#endif

    /// <inheritdoc />
    public void Dispose()
    {
        OrdinaryRunModeCompositionTests.DeleteFixtureDaprWorkspace(_directory);
        Directory.Delete(_directory, recursive: true);
    }

    private IConfiguration Configuration() => new ConfigurationBuilder().AddInMemoryCollection(_values).Build();
}
