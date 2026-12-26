// <copyright file="ProjectArchivePreviewResult.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Result of an interactive archive Preview request containing the bounded Preview, digest, and single-use opaque Confirmation Artifact on success.</summary>
/// <param name="HttpStatusCode">The HTTP-equivalent disposition code.</param>
/// <param name="Preview">The server Preview body on success only; null on refusal.</param>
/// <param name="PreviewDigest">The lowercase SHA-256 digest of the canonical Preview on success only.</param>
/// <param name="ConfirmationToken">The opaque single-use 15-minute Confirmation Artifact returned once to the caller on success only.</param>
/// <param name="ConfirmationExpiresAt">The UTC expiry instant of the Confirmation Artifact on success only.</param>
/// <param name="ReasonCode">Safe Metadata refusal reason code when unsuccessful.</param>
public sealed record ProjectArchivePreviewResult(
    int HttpStatusCode,
    ProjectArchivePreviewBody? Preview = null,
    string? PreviewDigest = null,
    string? ConfirmationToken = null,
    DateTimeOffset? ConfirmationExpiresAt = null,
    string? ReasonCode = null)
{
    /// <inheritdoc />
    public override string ToString()
        => $"ProjectArchivePreviewResult {{ HttpStatusCode = {HttpStatusCode}, ReasonCode = {ReasonCode}, Preview = {(Preview is null ? "null" : "[REDACTED]")}, ConfirmationToken = {(ConfirmationToken is null ? "null" : "[REDACTED]")} }}";
}
#endif
