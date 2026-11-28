// <copyright file="PersistedLegacyFolderClaimPlan.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Reconstruction;

using System.Collections.Generic;

/// <summary>Frozen decisions for resuming legacy fencing after a partial apply.</summary>
/// <param name="InventoryHash">The digest of the trusted fixture inventory.</param>
/// <param name="IncumbentClaims">Folder identities and their incumbent Projects.</param>
/// <param name="ClosedFolderIds">Folder identities that must stay closed.</param>
/// <param name="QuarantinedProjectIds">Project identities that must return unavailable.</param>
internal sealed record PersistedLegacyFolderClaimPlan(
    string InventoryHash,
    Dictionary<string, string> IncumbentClaims,
    string[] ClosedFolderIds,
    string[] QuarantinedProjectIds);
#endif
