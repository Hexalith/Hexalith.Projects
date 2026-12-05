namespace Hexalith.Projects.AppHost;

using System.Reflection;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using global::Aspire.Hosting.Dotnet;

/// <summary>Runs a project from its evaluated Release package output without building it again.</summary>
internal sealed class ProjectsPackageRuntimeProject(string projectPath, string targetPath) : IProjectMetadata
{
    /// <inheritdoc />
    public string ProjectPath => projectPath;

    /// <inheritdoc />
    public bool SuppressBuild => true;

    /// <inheritdoc />
    public string BuildWorkingDirectory => Path.GetDirectoryName(ProjectPath)!;

    /// <summary>Gets the exact entry assembly selected by the Release build.</summary>
    internal string TargetPath => targetPath;

    /// <summary>Adds the same Dotnet resource shape used by the package fixture without launching a project build.</summary>
    internal static IResourceBuilder<DotnetProjectResource> Add(
        IDistributedApplicationBuilder builder, string name, string projectPath, bool withHttpEndpoint)
    {
        string key = "ProjectsRuntimeTarget:" + Path.GetFullPath(projectPath);
        string? target = typeof(ProjectsPackageRuntimeProject).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .SingleOrDefault(item => item.Key == key)?.Value;
        if (target is null || !File.Exists(target) || !File.Exists(Path.ChangeExtension(target, "runtimeconfig.json"))
            || !File.Exists(Path.ChangeExtension(target, "deps.json")))
        {
            throw new InvalidOperationException("The selected Projects runtime requires its evaluated prebuilt Release package output: " + name);
        }

        var metadata = new ProjectsPackageRuntimeProject(projectPath, target);
        var resource = new DotnetProjectResource(name, metadata.BuildWorkingDirectory);
        var application = builder.AddResource(resource).WithAnnotation(metadata).WithArgs(target)
            .WithOtlpExporter()
            .WithEnvironment("DOTNET_WATCH", "false")
            // Release build output (not publish output) needs the Development static asset manifest.
            .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development");
        if (withHttpEndpoint) _ = application.WithHttpEndpoint();
        return application.WithEnvironment("ASPNETCORE_URLS",
            ReferenceExpression.Create($"http://127.0.0.1:{application.GetEndpoint("http").Property(EndpointProperty.TargetPort)}"));
    }
}
