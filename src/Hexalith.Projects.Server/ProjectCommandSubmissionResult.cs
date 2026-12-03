// <copyright file="ProjectCommandSubmissionResult.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server;

/// <summary>Result of submitting a command through the EventStore command pipeline.</summary>
/// <param name="Outcome">The submission outcome category.</param>
/// <param name="CorrelationId">The correlation identifier echoed by the pipeline (safe, sanitized).</param>
public sealed record ProjectCommandSubmissionResult(
    ProjectCommandSubmissionOutcome Outcome,
    string? CorrelationId)
{
    /// <summary>Creates an accepted result (202).</summary>
    /// <param name="correlationId">The correlation identifier.</param>
    /// <param name="idempotentReplay">Whether this was a logical replay.</param>
    /// <returns>An accepted submission result.</returns>
    public static ProjectCommandSubmissionResult Accepted(string? correlationId, bool idempotentReplay)
        => new(idempotentReplay ? ProjectCommandSubmissionOutcome.IdempotentReplay : ProjectCommandSubmissionOutcome.Accepted, correlationId);

    /// <summary>Creates a denial result (safe-denial 404).</summary>
    /// <param name="correlationId">The correlation identifier.</param>
    /// <returns>A denied submission result.</returns>
    public static ProjectCommandSubmissionResult Denied(string? correlationId)
        => new(ProjectCommandSubmissionOutcome.Denied, correlationId);
}
