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

    /// <summary>Resolves an assembly's clean 40-hex Git revision without falling back past a dirty or non-commit '+' suffix.</summary>
    /// <param name="informationalVersion">The assembly informational version attribute value, if any.</param>
    /// <param name="sourceRevisionIdMetadata">The <c>SourceRevisionId</c> assembly metadata value, if any.</param>
    /// <returns>The lowercase 40-hex Git revision, or null when absent, dirty, or malformed.</returns>
    internal static string? ResolveAssemblyRevision(string? informationalVersion, string? sourceRevisionIdMetadata)
    {
        if (!string.IsNullOrWhiteSpace(informationalVersion)
            && informationalVersion.Contains('+', StringComparison.Ordinal))
        {
            return ExtractGitRevision(informationalVersion);
        }

        return IsHexDigest(sourceRevisionIdMetadata, 40)
            ? sourceRevisionIdMetadata!.ToLowerInvariant()
            : null;
    }

    /// <summary>Resolves the runtime revision across entry and client assemblies, failing closed on missing, dirty, or mismatched revisions.</summary>
    /// <param name="hasEntryAssembly">Whether an entry assembly is present in the current host.</param>
    /// <param name="entryInformationalVersion">The entry assembly informational version, if any.</param>
    /// <param name="entrySourceRevisionId">The entry assembly <c>SourceRevisionId</c> metadata, if any.</param>
    /// <param name="clientInformationalVersion">The client assembly informational version, if any.</param>
    /// <param name="clientSourceRevisionId">The client assembly <c>SourceRevisionId</c> metadata, if any.</param>
    /// <returns>The verified lowercase 40-hex revision, or null when unavailable or mismatched.</returns>
    internal static string? ResolveRuntimeRevision(
        bool hasEntryAssembly,
        string? entryInformationalVersion,
        string? entrySourceRevisionId,
        string? clientInformationalVersion,
        string? clientSourceRevisionId)
    {
        string? clientRevision = ResolveAssemblyRevision(clientInformationalVersion, clientSourceRevisionId);
        if (!hasEntryAssembly)
        {
            return clientRevision;
        }

        string? entryRevision = ResolveAssemblyRevision(entryInformationalVersion, entrySourceRevisionId);
        if (entryRevision is null || clientRevision is null)
        {
            return null;
        }

        return string.Equals(entryRevision, clientRevision, StringComparison.OrdinalIgnoreCase)
            ? entryRevision
            : null;
    }

    private static ProjectsReadIntrinsicIdentity CaptureCurrent()
    {
        Assembly clientAssembly = typeof(ProjectsReadRouteSelection).Assembly;
        Assembly? entryAssembly = Assembly.GetEntryAssembly();
        string? revision = ResolveRuntimeRevision(
            hasEntryAssembly: entryAssembly is not null,
            entryInformationalVersion: GetInformationalVersion(entryAssembly),
            entrySourceRevisionId: GetSourceRevisionIdMetadata(entryAssembly),
            clientInformationalVersion: GetInformationalVersion(clientAssembly),
            clientSourceRevisionId: GetSourceRevisionIdMetadata(clientAssembly));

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

    private static string? GetInformationalVersion(Assembly? assembly)
        => assembly?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

    private static string? GetSourceRevisionIdMetadata(Assembly? assembly)
        => assembly?
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(static attr => string.Equals(attr.Key, "SourceRevisionId", StringComparison.Ordinal))?
            .Value;

    private static bool IsHexDigest(string? value, int expectedLength)
        => value?.Length == expectedLength && value.All(Uri.IsHexDigit);
}
