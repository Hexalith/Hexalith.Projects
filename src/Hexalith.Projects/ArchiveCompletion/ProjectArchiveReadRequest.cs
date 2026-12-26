// <copyright file="ProjectArchiveReadRequest.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.Projects.Contracts.Models;

namespace Hexalith.Projects.ArchiveCompletion;

/// <summary>Private expected archive completion values recovered from the committed task.</summary>
/// <param name="Scope">The exact admitted target and current read attempt.</param>
/// <param name="ExpectedReferencesSha256">Digest of the canonical structural references bound at admission.</param>
internal sealed record ProjectArchiveReadRequest(ProjectArchiveReadScope Scope, string ExpectedReferencesSha256)
{
    /// <summary>
    /// Hashes only canonical structural reference identities and states, excluding all Descriptive Metadata, display names, or labels.
    /// </summary>
    /// <param name="folder">The Project Folder reference, if present.</param>
    /// <param name="files">The linked File References, if any.</param>
    /// <param name="memories">The linked Memory References, if any.</param>
    /// <returns>A canonical lowercase SHA-256 hex digest.</returns>
    internal static string HashReferences(
        ProjectFolderReference? folder,
        IReadOnlyList<ProjectFileReference>? files,
        IReadOnlyList<ProjectMemoryReference>? memories)
    {
        object canonical = new
        {
            Folder = folder is null
                ? null
                : new
                {
                    folder.FolderId,
                    State = folder.ReferenceState.ToString(),
                },
            Files = (files ?? [])
                .OrderBy(static item => item.FileReferenceId, StringComparer.Ordinal)
                .ThenBy(static item => item.FolderId, StringComparer.Ordinal)
                .Select(static item => new
                {
                    item.FileReferenceId,
                    item.FolderId,
                    State = item.ReferenceState.ToString(),
                })
                .ToArray(),
            Memories = (memories ?? [])
                .OrderBy(static item => item.MemoryReferenceId, StringComparer.Ordinal)
                .Select(static item => new
                {
                    item.MemoryReferenceId,
                    State = item.ReferenceState.ToString(),
                })
                .ToArray(),
        };
        return Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(canonical, JsonSerializerOptions.Web)));
    }
}
