// <copyright file="ProjectFileReferenceValidationResult.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Folders;

/// <summary>Safe result from the Projects-to-Folders file-reference ACL boundary.</summary>
/// <param name="Outcome">The outcome category.</param>
/// <param name="CorrelationId">A safe correlation identifier.</param>
public sealed record ProjectFileReferenceValidationResult(
    ProjectFileReferenceValidationOutcome Outcome,
    string? CorrelationId)
{
    /// <summary>Creates an accepted result.</summary>
    /// <param name="correlationId">The safe correlation identifier.</param>
    /// <returns>An accepted validation result.</returns>
    public static ProjectFileReferenceValidationResult Accepted(string? correlationId)
        => new(ProjectFileReferenceValidationOutcome.Accepted, correlationId);
}
