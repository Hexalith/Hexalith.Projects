// <copyright file="ProjectFolderValidationOutcome.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Folders;

/// <summary>Safe outcome categories for Projects folder-reference validation.</summary>
public enum ProjectFolderValidationOutcome
{
    /// <summary>The Folders boundary confirmed the reference is currently usable.</summary>
    Accepted,

    /// <summary>The Projects-shaped request is invalid.</summary>
    ValidationFailed,

    /// <summary>The referenced folder is archived or otherwise inactive.</summary>
    Archived,

    /// <summary>The folder evidence is stale and must not be trusted for a mutation.</summary>
    Stale,

    /// <summary>The caller or folder is denied/hidden by Folders.</summary>
    Denied,

    /// <summary>The Folders boundary is unavailable or returned untrusted evidence.</summary>
    Unavailable,
}
