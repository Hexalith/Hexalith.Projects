// <copyright file="GetConversationStartSetupEndpoint.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server;

using System;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.Projects.Authorization;
using Hexalith.Projects.Context;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Projections.ConversationStartSetup;
using Hexalith.Projects.Projections.ProjectDetail;
using Hexalith.Projects.Server.Queries;

using Microsoft.AspNetCore.Http;

/// <summary>
/// Story 3.5 partial — adds the read-only
/// <c>GET /api/v1/projects/{projectId}/setup/conversation-start</c> endpoint that returns the
/// bounded subset of Project Setup Hexalith.Chatbot retrieves to start or resume a conversation
/// without re-querying every bounded context first (FR-20). Realizes AR-8's named
/// <c>ConversationStartSetupProjection</c> as a pure projector over the policy-assembled
/// <see cref="ProjectContext"/> (Story 3.1).
/// </summary>
/// <remarks>
/// Historical Setup keeps the fast path with no reference inventory. For typed policy, the retained
/// adapter supplies linked Project evidence and verifies named Conversations individually, without
/// fetching a page. Its response is still the bounded defaults and freshness contract.
/// </remarks>
public static partial class ProjectsDomainServiceEndpoints
{
    private static async Task<IResult> GetConversationStartSetupAsync(
        string projectId,
        HttpContext httpContext,
        IProjectTenantContextAccessor tenantContext,
        ProjectAuthorizationGate authorizationGate,
        ProjectContextInclusionPolicy contextPolicy,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        string correlationId = BeginQueryRequest(httpContext, out string? taskId);

        var prepared = await AuthorizeContextQueryAsync(
            projectId, httpContext, tenantContext, authorizationGate, correlationId, taskId, cancellationToken)
            .ConfigureAwait(false);
        if (prepared.Rejection is { } rejection)
        {
            return rejection;
        }

        ProjectDetailItem detail = prepared.Detail!;
        var tenantAccessResult = prepared.TenantAccess!;
        DateTimeOffset now = timeProvider.GetUtcNow();

        if (!ProjectContextConversationEvidenceResolver.FitsBudget(detail.Setup,
            (long)detail.FileReferences.Count + detail.MemoryReferences.Count))
        {
            return ReadModelUnavailable(correlationId, null);
        }

        bool hasPolicy = detail.Setup?.ReferencePolicy is { Count: > 0 };
        IReadOnlyList<ProjectContextConversationEvidence> conversations = hasPolicy
            ? await ResolveLegacyConversationEvidenceAsync(detail.Setup, [], projectId, httpContext, tenantContext,
                correlationId, now, cancellationToken).ConfigureAwait(false)
            : [];

        ProjectContextAssemblyResult assembled = contextPolicy.Assemble(
            new ProjectContextAssemblyContext(
                AuthoritativeTenantId: tenantContext.AuthoritativeTenantId,
                RequestedTenantId: tenantContext.AuthoritativeTenantId,
                ProjectId: projectId,
                OperationKind: ProjectContextOperationKind.GetConversationStartSetup,
                CorrelationId: correlationId,
                TaskId: taskId,
                Now: now),
            new ProjectContextProjectEvidence(detail),
            new ProjectContextTenantAccess(tenantAccessResult),
            new ProjectContextReferenceEvidence(
                ProjectFolder: hasPolicy ? detail.ProjectFolder : null,
                FileReferences: hasPolicy ? detail.FileReferences : [],
                MemoryReferences: hasPolicy ? detail.MemoryReferences : [],
                Conversations: conversations)
            {
                OwnerVerifiedConversationIds = hasPolicy
                    ? conversations.Select(item => item.ConversationId).ToHashSet(StringComparer.Ordinal) : null,
            });

        if (assembled.Context.AssemblyOutcome is ProjectContextAssemblyOutcome.Unauthorized
            or ProjectContextAssemblyOutcome.ProjectUnavailable)
        {
            return SafeDenial(correlationId, null);
        }

        if (hasPolicy && !await HasCurrentLegacyMembershipAsync(projectId, httpContext, tenantContext,
            correlationId, cancellationToken).ConfigureAwait(false)) return ReadModelUnavailable(correlationId, null);

        if (await ConfirmLegacyContextDisclosureAsync(projectId, prepared.Authority!, httpContext, tenantContext,
            authorizationGate, correlationId, taskId, cancellationToken).ConfigureAwait(false) is { } authorityChanged) return authorityChanged;

        if (assembled.Context.AssemblyOutcome == ProjectContextAssemblyOutcome.Unavailable)
        {
            return ReadModelUnavailable(correlationId, null);
        }

        // This is the retained journal row and global position, not the SDK-owned setup row.
        // Tenant authority permits disclosure but cannot establish currentness of that source.
        ConversationStartSetup body = ConversationStartSetupProjector.Project(assembled.Context) with
        {
            Freshness = ProjectContextFreshness.Stale,
        };

        httpContext.Response.Headers[FreshnessHeaderName] = body.Freshness.ToString();
        httpContext.Response.Headers["X-Hexalith-Projection-Watermark"] = detail.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return Results.Json(body, ResponseJsonOptions);
    }
}
