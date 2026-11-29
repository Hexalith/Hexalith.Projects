// <copyright file="ProjectHostAuthorizationFixture.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Tests;

using Hexalith.Projects.Authorization;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

/// <summary>Supplies policy evidence for the named Tenants and actions in transport fixtures.</summary>
internal sealed class ProjectHostAuthorizationFixture(string[] tenants, string[] actions)
    : IProjectEventStoreAuthorizationValidator, IProjectDaprPolicyEvidenceProvider
{
    /// <summary>Installs test evidence for the routes the fixture exercises.</summary>
    internal static void Add(IServiceCollection services, string[] tenants, params string[] actions)
    {
        ProjectHostAuthorizationFixture authority = new(tenants, actions);
        services.RemoveAll<IProjectEventStoreAuthorizationValidator>();
        services.AddSingleton<IProjectEventStoreAuthorizationValidator>(authority);
        services.RemoveAll<IProjectDaprPolicyEvidenceProvider>();
        services.AddSingleton<IProjectDaprPolicyEvidenceProvider>(authority);
    }

    /// <inheritdoc />
    public Task<EventStoreAuthorizationValidationResult> ValidateAsync(
        EventStoreAuthorizationValidationRequest request,
        CancellationToken cancellationToken = default)
        => Task.FromResult(tenants.Contains(request.TenantId, StringComparer.Ordinal) && actions.Contains(request.ActionToken, StringComparer.Ordinal)
            ? EventStoreAuthorizationValidationResult.Allowed("eventstore_validator_test_allow")
            : EventStoreAuthorizationValidationResult.Denied());

    /// <inheritdoc />
    public Task<ProjectDaprPolicyEvidenceResult> GetEvidenceAsync(
        string actionToken,
        string? correlationId,
        string? taskId,
        CancellationToken cancellationToken = default)
        => Task.FromResult(actions.Contains(actionToken, StringComparer.Ordinal)
            ? ProjectDaprPolicyEvidenceResult.Allowed()
            : ProjectDaprPolicyEvidenceResult.Denied());
}
