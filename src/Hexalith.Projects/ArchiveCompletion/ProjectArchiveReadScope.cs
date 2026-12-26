// <copyright file="ProjectArchiveReadScope.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.ArchiveCompletion;

/// <summary>Exact worker archive completion read scope verified against committed admission and current owner authority.</summary>
/// <param name="TenantId">The admitted Tenant.</param>
/// <param name="OriginalActorId">The admitted original actor, never the worker identity.</param>
/// <param name="ProjectId">The admitted Project.</param>
/// <param name="FolderId">The Folder bound at admission.</param>
/// <param name="ExpectedProjectVersion">The pre-archive stream version admitted for the archive.</param>
/// <param name="TaskId">The committed task identifier.</param>
/// <param name="StepKey">The stable completion read step key (<c>{taskId}/step/3</c>).</param>
/// <param name="Fence">The current worker lease generation.</param>
/// <param name="RequestSha256">The committed normalized intent digest.</param>
internal sealed record ProjectArchiveReadScope(
    string TenantId,
    string OriginalActorId,
    string ProjectId,
    string FolderId,
    long ExpectedProjectVersion,
    string TaskId,
    string StepKey,
    long Fence,
    string RequestSha256);
