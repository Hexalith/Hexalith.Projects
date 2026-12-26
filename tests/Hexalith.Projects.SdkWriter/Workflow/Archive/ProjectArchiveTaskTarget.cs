// <copyright file="ProjectArchiveTaskTarget.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Exact Tenant, original actor, Project, incumbent Folder, claim generation, and expected stream version bound to an archive task.</summary>
/// <param name="TenantId">The owning Tenant identifier.</param>
/// <param name="OriginalActorId">The authenticated original actor identifier.</param>
/// <param name="ProjectId">The target Active Project identifier.</param>
/// <param name="FolderId">The incumbent Project Folder bound at Preview/admission.</param>
/// <param name="FolderClaimGeneration">The outgoing AD-35 Folder claim generation, or null for historical Projects without a recorded claim generation.</param>
/// <param name="ExpectedProjectVersion">The expected pre-archive Project stream version.</param>
public sealed record ProjectArchiveTaskTarget(
    string TenantId,
    string OriginalActorId,
    string ProjectId,
    string FolderId,
    long? FolderClaimGeneration,
    long ExpectedProjectVersion);
#endif
