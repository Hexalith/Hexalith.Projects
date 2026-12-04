// <copyright file="IConversationStartSetupCurrentProofSource.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Queries;

using Hexalith.EventStore.Contracts.Projections;

/// <summary>Reads EventStore-owned evidence for the exact selection under the original verified caller.</summary>
public interface IConversationStartSetupCurrentProofSource
{
    /// <summary>Returns the selected, terminal source proof or no proof if it is unavailable.</summary>
    Task<ProjectionCurrentProof?> InspectAsync(ProjectionOwnerSelection owner, CancellationToken cancellationToken);
}
