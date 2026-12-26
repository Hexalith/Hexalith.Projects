// <copyright file="ProjectArchiveReadResult.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.ArchiveCompletion;

/// <summary>Internal archive completion proof or safe failure, with no projected content.</summary>
/// <param name="Outcome">The confirmation outcome.</param>
/// <param name="ObservedVersion">The observed projected sequence number when a valid read model was inspected.</param>
/// <param name="ConfirmedScope">The exact scope observed on success only.</param>
internal sealed record ProjectArchiveReadResult(
    ProjectArchiveReadOutcome Outcome,
    long? ObservedVersion = null,
    ProjectArchiveReadScope? ConfirmedScope = null);
