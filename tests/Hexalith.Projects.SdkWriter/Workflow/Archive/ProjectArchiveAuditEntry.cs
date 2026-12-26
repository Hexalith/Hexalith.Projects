// <copyright file="ProjectArchiveAuditEntry.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Allowlisted AD-26 Safe Metadata audit record for Story 7.13 archive Preview inspection, denials, admission, cancellation, and v1 Boolean-flag refusal. Never contains Descriptive Metadata, Preview bodies, Confirmation tokens, credentials, or foreign payloads.</summary>
/// <param name="AuditId">Unique opaque audit identifier.</param>
/// <param name="TenantId">The sanitized owning Tenant identifier, or empty when unavailable.</param>
/// <param name="ActorId">The sanitized original actor identifier, or empty when unavailable.</param>
/// <param name="EventType">The canonical Safe Metadata audit event type (for example <c>archive.preview_inspection</c>, <c>archive.denial</c>, <c>archive.task_admitted</c>, <c>archive.v1_boolean_flag_refused</c>, <c>archive.task_cancelled</c>).</param>
/// <param name="Outcome">The canonical Safe Metadata outcome code.</param>
/// <param name="ReasonCode">The optional Safe Metadata refusal or transition reason code.</param>
/// <param name="CallerRole">The verified caller role when defined.</param>
/// <param name="Surface">The originating ingress surface when defined.</param>
/// <param name="ProjectId">The sanitized Project identifier when same-Tenant disclosure is safe, or null.</param>
/// <param name="FolderId">The sanitized Folder identifier when bound and safe, or null.</param>
/// <param name="TaskId">The sanitized Durable Task identifier when admitted, or null.</param>
/// <param name="CorrelationId">The sanitized correlation identifier, or null.</param>
/// <param name="OccurredAt">The UTC timestamp when the audit entry was recorded.</param>
public sealed record ProjectArchiveAuditEntry(
    string AuditId,
    string TenantId,
    string ActorId,
    string EventType,
    string Outcome,
    string? ReasonCode,
    ProjectArchiveCallerRole? CallerRole,
    ProjectArchiveSurface? Surface,
    string? ProjectId,
    string? FolderId,
    string? TaskId,
    string? CorrelationId,
    DateTimeOffset OccurredAt);
#endif
