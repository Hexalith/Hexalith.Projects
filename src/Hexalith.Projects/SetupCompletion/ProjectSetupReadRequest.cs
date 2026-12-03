namespace Hexalith.Projects.SetupCompletion;

using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.Projects.Contracts.Models;

/// <summary>Private expected values recovered from the committed task.</summary>
/// <param name="Scope">The exact admitted target and current read attempt.</param>
/// <param name="Setup">Every normalized Setup value, including typed policy.</param>
/// <param name="MetadataReferenceSha256">Digest of the unchanged opaque metadata reference at admission.</param>
internal sealed record ProjectSetupReadRequest(ProjectSetupReadScope Scope, ProjectSetup Setup, string MetadataReferenceSha256)
{
    /// <summary>Hashes the exact opaque reference, with a distinct encoding for an absent reference.</summary>
    internal static string HashMetadataReference(string? reference)
        => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(reference)));
}
