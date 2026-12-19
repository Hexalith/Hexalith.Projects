// <copyright file="ProjectCreationAuditEntry.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.SdkWriter.Workflow;

using System;

using Hexalith.Projects.SdkWriter.Admission;

/// <summary>
/// Allowlisted Safe Metadata audit record for Story 7.1 Project creation workflow outcomes (AD-26, Inv 5).
/// Never stores raw descriptions, setup metadata, secrets, paths, or rejected input values.
/// </summary>
/// <param name="TenantId">The sanitized owning Tenant identifier, or empty when admission failed before Tenant validation.</param>
/// <param name="TaskId">The sanitized Durable Task identifier when admitted or associated within the same Tenant, or null.</param>
/// <param name="ProjectId">The sanitized Project identifier when visible and confirmed, or null while hidden or refused.</param>
/// <param name="FolderId">The sanitized Folder identifier when established or recovered, or null.</param>
/// <param name="CallerClass">The defined caller persona class, or null when unknown or undefined.</param>
/// <param name="Surface">The sanitized originating surface identifier, or null.</param>
/// <param name="Outcome">The workflow outcome status.</param>
/// <param name="ReasonCode">The Safe Metadata reason code, or null.</param>
/// <param name="OccurredAt">The UTC timestamp when the audit record was emitted.</param>
public sealed record ProjectCreationAuditEntry(
    string TenantId,
    string? TaskId,
    string? ProjectId,
    string? FolderId,
    ProjectCreationCallerClass? CallerClass,
    string? Surface,
    ProjectCreationWorkflowStatus Outcome,
    string? ReasonCode,
    DateTimeOffset OccurredAt);
