namespace Hexalith.Projects.AppHost;

using System.Text.Json;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using global::Aspire.Hosting.Dotnet;
using global::Aspire.Hosting.Publishing;

using CommunityToolkit.Aspire.Hosting.Dapr;

using Hexalith.Projects.Aspire;

/// <summary>Declares and renders the standalone publish-mode Conversation-start projection store.</summary>
internal static class PublishedProjectsConversationStartStore
{
    private const string ComponentName = "projects-conversation-start-setup";
    private const string ComponentType = "state.redis";

    /// <summary>Binds the store exclusively to Projects and includes its provider configuration in the published manifest.</summary>
    internal static void Add(
        IDistributedApplicationBuilder builder,
        IResourceBuilder<DotnetProjectResource> projects,
        string redisHost)
    {
        var setupStore = builder.AddDaprComponent(ComponentName, ComponentType)
            .WithMetadata("redisHost", redisHost)
            .WithMetadata("keyPrefix", "name")
            .WithManifestPublishingCallback(context => WriteManifest(context, redisHost));
        IDaprSidecarResource projectsSidecar = projects.Resource.Annotations.OfType<DaprSidecarAnnotation>().Single().Sidecar;
        _ = builder.CreateResourceBuilder(projectsSidecar).WithReference(setupStore);
    }

    private static void WriteManifest(ManifestPublishingContext context, string redisHost)
    {
        // The Toolkit's generic component manifest omits metadata. Publish a concrete component
        // beside the manifest and point localPath to it, as for a file-backed Toolkit component.
        context.CancellationToken.ThrowIfCancellationRequested();
        string outputDirectory = Path.GetDirectoryName(Path.GetFullPath(context.ManifestPath))!;
        string componentPath = Path.Combine(outputDirectory, $"{ComponentName}.yaml");
        string yaml = $$"""
            apiVersion: dapr.io/v1alpha1
            kind: Component
            metadata:
              name: {{ComponentName}}
            spec:
              type: {{ComponentType}}
              version: v1
              metadata:
                - name: redisHost
                  value: {{JsonSerializer.Serialize(redisHost)}}
                - name: keyPrefix
                  value: "name"
            scopes:
              - {{ProjectsAspireModule.ProjectsAppId}}
            """;
        string temporaryPath = Path.Combine(outputDirectory, $".{ComponentName}-{Guid.NewGuid():N}.tmp");
        using var output = File.Open(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (var writer = new StreamWriter(output))
            {
                writer.Write(yaml.ReplaceLineEndings("\n"));
                writer.Write('\n');
            }

            File.Move(temporaryPath, componentPath, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }

        context.Writer.WriteString("type", "dapr.component.v0");
        context.Writer.WriteStartObject("daprComponent");
        context.Writer.WriteString("type", ComponentType);
        context.Writer.WriteString("localPath", context.GetManifestRelativePath(componentPath));
        context.Writer.WriteEndObject();
    }
}
