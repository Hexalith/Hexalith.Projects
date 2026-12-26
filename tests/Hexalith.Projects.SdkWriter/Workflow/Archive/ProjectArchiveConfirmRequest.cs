// <copyright file="ProjectArchiveConfirmRequest.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Caller confirmation payload submitted to admit a durable Project archive task.</summary>
/// <param name="ProjectId">The target Active Project identifier.</param>
/// <param name="ExpectedProjectVersion">The expected pre-archive Project stream version from the Preview.</param>
/// <param name="PreviewDigest">The lowercase SHA-256 Preview digest returned by the server Preview.</param>
/// <param name="ConfirmationToken">The single-use opaque Confirmation Artifact returned by the server Preview.</param>
public sealed record ProjectArchiveConfirmRequest(
    string ProjectId,
    long ExpectedProjectVersion,
    string PreviewDigest,
    string ConfirmationToken)
{
    /// <inheritdoc />
    public override string ToString()
        => $"ProjectArchiveConfirmRequest {{ ProjectId = {ProjectId}, ExpectedProjectVersion = {ExpectedProjectVersion}, ConfirmationToken = [REDACTED] }}";
}
#endif
