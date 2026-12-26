// <copyright file="ProjectArchiveReadOutcome.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.ArchiveCompletion;

/// <summary>Content-free internal archive confirmation outcomes. These are not public query or task response codes.</summary>
internal enum ProjectArchiveReadOutcome
{
    /// <summary>Owner authority or read evidence is unavailable.</summary>
    Unavailable,

    /// <summary>Current original-actor authority refused the read.</summary>
    Denied,

    /// <summary>The projection is behind, degraded, or changed during the read.</summary>
    Stale,

    /// <summary>The task, fence, request, or projected resource does not match the admitted scope.</summary>
    WrongScope,

    /// <summary>The projection has advanced beyond the required version.</summary>
    LaterVersion,

    /// <summary>The projected Project is not in the Archived lifecycle state.</summary>
    NotArchived,

    /// <summary>The projected auditable references differ from the references bound at admission.</summary>
    ReferencesMismatch,

    /// <summary>Authorization, exact-version, archived lifecycle, and reference auditability checks passed.</summary>
    Confirmed,
}
