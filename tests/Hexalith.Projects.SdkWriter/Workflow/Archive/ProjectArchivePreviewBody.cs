// <copyright file="ProjectArchivePreviewBody.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Server Preview payload disclosed only to an authorized interactive caller prior to archive confirmation. Never persisted in receipts, audit rows, or logs.</summary>
/// <param name="ProjectId">The target Active Project identifier.</param>
/// <param name="ProjectName">The Descriptive Metadata display name of the Project.</param>
/// <param name="Description">The optional Descriptive Metadata description of the Project.</param>
/// <param name="FolderId">The incumbent Project Folder identifier.</param>
/// <param name="FolderClaimGeneration">The outgoing AD-35 Folder claim generation to release after commit, if recorded.</param>
/// <param name="ExpectedProjectVersion">The current Active Project stream version bound to the Preview.</param>
/// <param name="LinkedFileCount">The number of linked File References retained as auditable history.</param>
/// <param name="LinkedMemoryCount">The number of linked Memory References retained as auditable history.</param>
/// <param name="ReleasesOutgoingFolderClaim">Whether archiving releases an outgoing AD-35 Folder claim after commit.</param>
/// <param name="RetainsAuditableReferences">Whether existing Folder, File, and Memory references remain intact and auditable.</param>
public sealed record ProjectArchivePreviewBody(
    string ProjectId,
    string ProjectName,
    string? Description,
    string FolderId,
    long? FolderClaimGeneration,
    long ExpectedProjectVersion,
    int LinkedFileCount,
    int LinkedMemoryCount,
    bool ReleasesOutgoingFolderClaim,
    bool RetainsAuditableReferences)
{
    /// <inheritdoc />
    public override string ToString()
        => $"ProjectArchivePreviewBody {{ ProjectId = {ProjectId}, ExpectedProjectVersion = {ExpectedProjectVersion}, Preview = [REDACTED] }}";
}
#endif
