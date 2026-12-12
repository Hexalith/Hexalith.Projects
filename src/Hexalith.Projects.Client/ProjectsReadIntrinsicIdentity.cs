namespace Hexalith.Projects.Client;

using System.Collections.ObjectModel;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.Projects.Client.Generated;
using Hexalith.Projects.Contracts.Queries;

/// <summary>
/// Captures the compiled contract hash, running assembly revision, and loaded dependency assembly fingerprints
/// for intrinsic read-cutover gate binding.
/// </summary>
/// <param name="SourceRevision">The 40-character hexadecimal Git commit revision embedded in the running client assembly, or null when unavailable.</param>
/// <param name="ContractHash">The compiled 64-character hexadecimal SHA-256 contract spine digest.</param>
/// <param name="DependencyFingerprints">SHA-256 fingerprints keyed by assembly simple name for the loaded read-cutover dependency graph.</param>
public sealed record ProjectsReadIntrinsicIdentity(
    string? SourceRevision,
    string ContractHash,
    IReadOnlyDictionary<string, string> DependencyFingerprints)
{
    private static readonly Lazy<ProjectsReadIntrinsicIdentity> CurrentIdentity = new(CaptureCurrent);

    /// <summary>Gets the intrinsic identity captured from the currently loaded runtime assemblies.</summary>
    public static ProjectsReadIntrinsicIdentity Current => CurrentIdentity.Value;

    /// <summary>Extracts an exact 40-character hexadecimal Git revision from an assembly informational version string.</summary>
    /// <param name="informationalVersion">The value of <see cref="AssemblyInformationalVersionAttribute.InformationalVersion"/>.</param>
    /// <returns>The lowercase 40-character hexadecimal commit SHA, or null when absent, malformed, or dirty.</returns>
    public static string? ExtractGitRevision(string? informationalVersion)
    {
        if (string.IsNullOrWhiteSpace(informationalVersion))
        {
            return null;
        }

        int plusIndex = informationalVersion.IndexOf('+', StringComparison.Ordinal);
        if (plusIndex < 0 || plusIndex + 1 >= informationalVersion.Length)
        {
            return null;
        }

        string candidate = informationalVersion[(plusIndex + 1)..];
        return IsHexDigest(candidate, 40) ? candidate.ToLowerInvariant() : null;
    }

    /// <summary>Computes a deterministic 64-character hexadecimal SHA-256 fingerprint for a loaded assembly.</summary>
    /// <param name="assembly">The loaded runtime assembly.</param>
    /// <returns>The lowercase 64-character hexadecimal SHA-256 digest of the assembly image or module identity.</returns>
    public static string ComputeAssemblyFingerprint(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        if (!string.IsNullOrWhiteSpace(assembly.Location) && File.Exists(assembly.Location))
        {
            using FileStream stream = File.OpenRead(assembly.Location);
            return Convert.ToHexStringLower(SHA256.HashData(stream));
        }

        string? informationalVersion = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;
        string identity = string.Join(
            '|',
            assembly.FullName ?? assembly.GetName().Name ?? string.Empty,
            informationalVersion ?? string.Empty,
            assembly.ManifestModule.ModuleVersionId.ToString("N"));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
    }

    private static ProjectsReadIntrinsicIdentity CaptureCurrent()
    {
        Assembly clientAssembly = typeof(ProjectsReadRouteSelection).Assembly;
        Assembly? entryAssembly = Assembly.GetEntryAssembly();
        string? revision = TryGetRevision(entryAssembly) ?? TryGetRevision(clientAssembly);

        List<Assembly> boundAssemblies =
        [
            clientAssembly,
            typeof(ListProjectsQuery).Assembly,
            typeof(IEventStoreGatewayClient).Assembly,
            typeof(QueryEnvelope).Assembly,
        ];
        if (entryAssembly is not null && !boundAssemblies.Contains(entryAssembly))
        {
            boundAssemblies.Add(entryAssembly);
        }

        SortedDictionary<string, string> fingerprints = new(StringComparer.Ordinal);
        foreach (Assembly assembly in boundAssemblies)
        {
            string name = assembly.GetName().Name ?? throw new InvalidOperationException("Bound assembly has no simple name.");
            fingerprints[name] = ComputeAssemblyFingerprint(assembly);
        }

        return new ProjectsReadIntrinsicIdentity(
            revision,
            HexalithProjectsGeneratedArtifacts.ContractSpineSha256,
            new ReadOnlyDictionary<string, string>(fingerprints));
    }

    private static string? TryGetRevision(Assembly? assembly)
    {
        if (assembly is null)
        {
            return null;
        }

        string? revision = ExtractGitRevision(
            assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
        if (revision is not null)
        {
            return revision;
        }

        string? metadataRevision = assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(static attr => string.Equals(attr.Key, "SourceRevisionId", StringComparison.Ordinal))?
            .Value;
        return IsHexDigest(metadataRevision, 40) ? metadataRevision!.ToLowerInvariant() : null;
    }

    private static bool IsHexDigest(string? value, int expectedLength)
        => value?.Length == expectedLength && value.All(Uri.IsHexDigit);
}
