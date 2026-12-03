namespace Hexalith.Projects.Integration.Tests;

using System.Text.Json;

using global::Aspire.Hosting.ApplicationModel;
using global::Aspire.Hosting.Publishing;
using global::Aspire.Hosting.Testing;

using CommunityToolkit.Aspire.Hosting.Dapr;

using Hexalith.Projects.Aspire;
using Hexalith.Projects.Server.Projections.ConversationStartSetup;

using Shouldly;

using Xunit;

using YamlDotNet.RepresentationModel;

/// <summary>Verifies the published AppHost model includes the Conversation-start projection store.</summary>
public sealed class PublishedConversationStartTopologyTests
{
    /// <summary>Checks the real publish-mode model, emitted configuration and Projects-only store ownership.</summary>
    [Fact]
    public async Task PublishedProjectsSidecarUsesTheConversationStartStoreAsync()
    {
        const string redisHost = "redis.example.test:6380";
        IDistributedApplicationTestingBuilder builder = await DistributedApplicationTestingBuilder
            .CreateAsync<global::Projects.Hexalith_Projects_AppHost>(
                ["--operation", "publish", "--EnableKeycloak=false", "--Projects:E2E:LiveFixtures=false",
                    "--Projects:SupportedReads:Enabled=false", "--Projects:SupportedReads:Browser:Enabled=false",
                    "--Projects:IsolatedLiveFixtures:Enabled=false", $"--Dapr:RedisHost={redisHost}"],
                TestContext.Current.CancellationToken).ConfigureAwait(true);
        await using var lifetime = builder.ConfigureAwait(true);
        builder.ExecutionContext.IsPublishMode.ShouldBeTrue();

        IDaprComponentResource store = builder.Resources.OfType<IDaprComponentResource>()
            .Where(resource => resource.Name == ConversationStartSetupProjectionHandler.StoreName).ShouldHaveSingleItem();
        store.Type.ShouldBe("state.redis");
        IResource[] owners = [.. builder.Resources.SelectMany(resource => resource.Annotations.OfType<DaprSidecarAnnotation>()
            .SelectMany(annotation => annotation.Sidecar.Annotations.OfType<DaprComponentReferenceAnnotation>())
            .Where(reference => ReferenceEquals(reference.Component, store))
            .Select(_ => resource))];
        owners.ShouldHaveSingleItem().Name.ShouldBe(ProjectsAspireModule.ProjectsAppId);

        DirectoryInfo output = Directory.CreateTempSubdirectory("projects-setup-publish-");
        try
        {
            string manifestPath = Path.Combine(output.FullName, "manifest.json");
            var callback = store.Annotations.OfType<ManifestPublishingCallbackAnnotation>().ShouldHaveSingleItem().Callback!;
            using var json = new MemoryStream();
            using (var writer = new Utf8JsonWriter(json))
            {
                writer.WriteStartObject();
                await callback(new ManifestPublishingContext(builder.ExecutionContext, manifestPath, writer, TestContext.Current.CancellationToken))
                    .ConfigureAwait(true);
                writer.WriteEndObject();
            }

            using var manifest = JsonDocument.Parse(json.ToArray());
            JsonElement component = manifest.RootElement.GetProperty("daprComponent");
            manifest.RootElement.GetProperty("type").GetString().ShouldBe("dapr.component.v0");
            component.GetProperty("type").GetString().ShouldBe("state.redis");
            string localPath = component.GetProperty("localPath").GetString()!;
            localPath.ShouldBe($"{ConversationStartSetupProjectionHandler.StoreName}.yaml");

            var yaml = new YamlStream();
            using (var reader = File.OpenText(Path.Combine(output.FullName, localPath)))
            {
                yaml.Load(reader);
            }

            var root = yaml.Documents.ShouldHaveSingleItem().RootNode.ShouldBeOfType<YamlMappingNode>();
            root["kind"].ToString().ShouldBe("Component");
            root["metadata"].ShouldBeOfType<YamlMappingNode>()["name"].ToString().ShouldBe(ConversationStartSetupProjectionHandler.StoreName);
            root["scopes"].ShouldBeOfType<YamlSequenceNode>().Children.Select(scope => scope.ToString())
                .ShouldBe([ProjectsAspireModule.ProjectsAppId]);
            var spec = root["spec"].ShouldBeOfType<YamlMappingNode>();
            spec["type"].ToString().ShouldBe("state.redis");
            var metadata = spec["metadata"].ShouldBeOfType<YamlSequenceNode>().Children.Cast<YamlMappingNode>()
                .ToDictionary(item => item["name"].ToString(), item => item["value"].ToString(), StringComparer.Ordinal);
            metadata["redisHost"].ShouldBe(redisHost);
            metadata["keyPrefix"].ShouldBe("name");
        }
        finally
        {
            output.Delete(recursive: true);
        }
    }
}
