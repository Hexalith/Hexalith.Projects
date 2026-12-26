// <copyright file="VerifiedProjectArchiveCaller.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Verified ingress caller context for Story 7.13 archive Preview, confirmation, cancellation, and polling.</summary>
/// <param name="TenantId">The authoritative managed Tenant identifier from ingress authentication.</param>
/// <param name="OriginalActorId">The authenticated original human actor identifier.</param>
/// <param name="Role">The verified caller role.</param>
/// <param name="Surface">The originating ingress surface.</param>
/// <param name="SessionId">The interactive session identifier bound to the Confirmation Artifact, or null for non-interactive calls.</param>
/// <param name="IsInteractive">Whether ingress authenticated an interactive human session.</param>
/// <param name="AuthorizationEvidenceVersion">The current authorization-evidence watermark/version bound into the Confirmation Artifact.</param>
/// <param name="HasDescriptiveMetadataInspectionPermission">Whether the caller holds current per-Tenant <c>projects:inspect_descriptive_metadata</c> permission.</param>
/// <param name="CorrelationId">Optional Safe Metadata correlation identifier.</param>
public sealed record VerifiedProjectArchiveCaller(
    string TenantId,
    string OriginalActorId,
    ProjectArchiveCallerRole Role,
    ProjectArchiveSurface Surface,
    string? SessionId,
    bool IsInteractive,
    string AuthorizationEvidenceVersion,
    bool HasDescriptiveMetadataInspectionPermission = false,
    string? CorrelationId = null);
#endif
