// <copyright file="ConversationStartSetupProjectionSelection.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Projections.ConversationStartSetup;

using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Streams;

/// <summary>Content-free proof metadata promoted in the exact same SDK batch and store as the setup detail.</summary>
/// <param name="ProjectionVersion">The digest binding the full detail and original native source.</param>
/// <param name="ProjectionOwner">The selection used by the SDK receipt protocol.</param>
/// <param name="NativeSourceProof">The native prefix independently verified before publication.</param>
internal sealed record ConversationStartSetupProjectionSelection(
    string ProjectionVersion, ProjectionOwnerSelection ProjectionOwner, NativeSourceProof NativeSourceProof);
