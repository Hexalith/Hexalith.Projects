// <copyright file="ProjectArchiveTaskResult.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
using Hexalith.EventStore.DomainService.DurableTasks;

namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Safe public result for archive confirmation, worker progress, cancellation, and polling. Never contains Descriptive Metadata, Preview bodies, tokens, or private intent.</summary>
/// <param name="HttpStatusCode">The HTTP-equivalent disposition code.</param>
/// <param name="TaskId">The admitted task identifier when disclosure is permitted.</param>
/// <param name="Status">The persisted task status when disclosure is permitted.</param>
/// <param name="ReasonCode">Safe Metadata reason or recovery code (for example <c>RenewPreview</c>).</param>
public sealed record ProjectArchiveTaskResult(
    int HttpStatusCode,
    string? TaskId = null,
    DurableTaskStatus? Status = null,
    string? ReasonCode = null);
#endif
