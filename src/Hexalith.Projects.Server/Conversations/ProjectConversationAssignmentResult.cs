// <copyright file="ProjectConversationAssignmentResult.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Conversations;

/// <summary>Result of a Projects conversation assignment request.</summary>
/// <param name="Outcome">The outcome category.</param>
/// <param name="CorrelationId">The safe upstream correlation identifier when available.</param>
public sealed record ProjectConversationAssignmentResult(
    ProjectConversationAssignmentOutcome Outcome,
    string? CorrelationId)
{
    /// <summary>Creates an accepted result.</summary>
    public static ProjectConversationAssignmentResult Accepted(string? correlationId) =>
        new(ProjectConversationAssignmentOutcome.Accepted, correlationId);
}
