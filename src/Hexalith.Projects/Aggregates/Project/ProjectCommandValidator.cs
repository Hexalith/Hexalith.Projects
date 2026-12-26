// <copyright file="ProjectCommandValidator.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Aggregates.Project;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

using Hexalith.Projects.Context;

using Hexalith.Projects.Contracts.Commands;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Contracts.Models;

/// <summary>
/// Pure boundary validator for Projects commands (FR-19). Mirrors the Folders
/// <c>FolderCommandValidator</c>: Tier-1, no Dapr/network/ACL/HTTP. It enforces the only-required-input
/// rule (a non-empty project name), fails closed on a missing/unauthorized tenant, validates the
/// project-id shape without <c>Guid.TryParse</c> (ULID-shaped per R2-A7), and rejects unsafe setup
/// content — raw secrets, unrestricted/local file paths, unsupported reference types, and
/// foreign-context payloads — returning the rejected field NAME only (never its value).
/// </summary>
/// <remarks>
/// The accepted result also carries the canonical idempotency fingerprint. The fingerprint reuses the
/// Story 1.3 canonical hasher <em>semantics</em> (operation line + ordered <c>field=…;present=…;value=…</c>
/// lines, joined with <c>\n</c>, SHA-256, <c>sha256:</c>-prefixed) over the spine's
/// <c>x-hexalith-idempotency-equivalence</c> field list (<c>project_metadata.display_name</c>,
/// <c>request_schema_version</c>) — not a parallel scheme. It is recomputed here without a dependency on
/// the Client project (domain core stays pure: no Newtonsoft, no Client reference).
/// </remarks>
public static class ProjectCommandValidator
{
    internal const int MaxNameLength = 160;
    internal const int MaxDescriptionLength = 512;
    internal const int MaxSetupMetadataLength = 512;
    internal const int MaxSetupTextLength = 512;
    internal const int MaxSetupTextItems = 16;
    internal const int MaxSetupSourceKinds = 4;
    internal const int MaxReferenceIdentifierLength = 128;
    internal const int MaxAggregateIdentifierLength = 256;

    // The request schema version the spine's CreateProjectRequest pins. Part of the idempotency
    // equivalence list, so it is canonicalized into the fingerprint.
    private const string RequestSchemaVersion = "v1";

    // Substring blocklist for free-form metadata (name/description/setup). Catches payload-shaped
    // leakage — secrets/tokens, file/URL/path markers, transcript/diff bodies, foreign-context
    // markers — cross-checked against PayloadClassification.ForbiddenContent (Story 1.2). Matching is
    // case-insensitive after NFC-normalization.
    private static readonly string[] ForbiddenMetadataSubstrings =
    [
        "credential",
        "token",
        "secret",
        "password",
        "api-key",
        "apikey",
        "raw file",
        "file content",
        "filecontents",
        "memory body",
        "memorybody",
        "raw prompt",
        "rawprompt",
        "transcript",
        "diff --git",
        "generated context",
        "model provider",
        "model-provider",
        "model=",
        "model:",
        "model id",
        "modelid",
        "provider payload",
        "provider=",
        "provider:",
        "provider id",
        "providerid",
        "begin rsa",
        "-----begin",
        "://",
        "\\",
        "/",
        "..",
    ];

    // Task-only guard. Apply after the existing text length and normalization checks so the
    // patterns do not change legacy acceptance or fingerprint semantics.
    private static readonly Regex TaskCredentialPattern = new(
        @"\b(?:sk[-_](?:[a-z0-9]+[-_])*[a-z0-9]{12,}|gh[pousr]_[a-z0-9]{12,}|github_pat_[a-z0-9_]{12,}|xox[baprs]-[a-z0-9-]{12,}|(?:AKIA|ASIA)[A-Z0-9]{16}|AIza[a-z0-9_-]{20,}|Bearer\s+(?:[a-z0-9_.=+\-]*[0-9_.=+\-][a-z0-9_.=+\-]*|[a-z]{16,})|(?:BEGIN\s+(?:[a-z0-9]+\s+)*PRIVATE\s+KEY)|(?:PRIVATE\s+KEY\s*[:=]))|^Bearer\s+[a-z0-9_.=+\-]{8,}|(?:^|;)\s*(?:uid|user(?:\s*(?:id|name))?|pwd|pass|shared\s*access\s*key|account\s*key|client\s*secret)\s*=",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    private static readonly JsonSerializerOptions CanonicalJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// Validates a <see cref="CreateProject"/> command and computes its canonical idempotency
    /// fingerprint.
    /// </summary>
    /// <param name="command">The create command to validate.</param>
    /// <returns>An accepted result with canonical fields + fingerprint, or a rejected result with the code and the field NAME.</returns>
    public static ProjectCommandValidationResult Validate(CreateProject command)
    {
        ArgumentNullException.ThrowIfNull(command);

        ProjectCommandValidationResult common = ValidateCommon(command);
        if (!common.IsAccepted)
        {
            return common;
        }

        bool useRawDisplayName = ContainsFingerprintSeparator(command.Name);
        if (useRawDisplayName && command.Name.Length > MaxNameLength)
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, nameof(command.Name));
        }

        // The only required user input is the project name.
        if (string.IsNullOrWhiteSpace(command.Name) || command.Name.Trim().Length > MaxNameLength || !IsSafeMetadata(command.Name))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, nameof(command.Name));
        }

        if (!IsSafeOptionalMetadata(command.Description, MaxDescriptionLength))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, nameof(command.Description));
        }

        if (!IsSafeOptionalMetadata(command.SetupMetadata, MaxSetupMetadataLength))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, nameof(command.SetupMetadata));
        }

        // Envelope identifiers must be present and free of control/line-separator characters so they
        // cannot smuggle log/trace injection downstream.
        if (!IsSafeEnvelopeIdentifier(command.ActorPrincipalId)
            || !IsSafeEnvelopeIdentifier(command.CorrelationId)
            || !IsSafeEnvelopeIdentifier(command.TaskId)
            || !IsSafeEnvelopeIdentifier(command.IdempotencyKey))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, "envelope");
        }

        string canonicalName = command.Name.Trim();
        string? canonicalDescription = string.IsNullOrWhiteSpace(command.Description) ? null : command.Description.Trim();
        string? canonicalSetupMetadata = string.IsNullOrWhiteSpace(command.SetupMetadata) ? null : command.SetupMetadata.Trim();

        return ProjectCommandValidationResult.Accepted(
            canonicalName,
            canonicalDescription,
            canonicalSetupMetadata,
            ComputeIdempotencyFingerprint(useRawDisplayName ? command.Name : canonicalName));
    }

    /// <summary>
    /// Validates a <see cref="UpdateProjectSetup"/> command and computes its canonical idempotency
    /// fingerprint.
    /// </summary>
    /// <param name="command">The setup update command.</param>
    /// <returns>An accepted result with canonical setup, or a rejected result with field NAME only.</returns>
    public static ProjectCommandValidationResult Validate(UpdateProjectSetup command)
    {
        ArgumentNullException.ThrowIfNull(command);

        ProjectCommandValidationResult common = ValidateCommon(command);
        if (!common.IsAccepted)
        {
            return common;
        }

        ProjectSetup? sourceSetup = command.Setup;
        if (sourceSetup is null || sourceSetup.ReferencePolicy is not null)
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, "setup");
        }

        ProjectSetup setup = SnapshotSetup(sourceSetup);
        bool useRawSetup = ContainsFingerprintSeparator(setup);
        ProjectSetup? canonical = CanonicalizeSetup(setup, useRawSetup, out string? rejectedField);
        return canonical is null
            ? ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, rejectedField)
            : ProjectCommandValidationResult.AcceptedSetup(
                canonical,
                ComputeUpdateProjectSetupFingerprint(useRawSetup ? setup : canonical));
    }

    /// <summary>Validates and normalizes a task-only Setup intent using shared FR-19 validation.</summary>
    /// <param name="setup">The Setup intent to validate.</param>
    /// <returns>Canonical Setup, or null for unsupported or unsafe input.</returns>
    public static ProjectSetup? NormalizeTaskSetup(ProjectSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ProjectSetup snapshot = SnapshotSetup(setup);
        ProjectSetup? canonical = CanonicalizeSetup(snapshot, ContainsFingerprintSeparator(snapshot), out _);
        if (canonical is null || canonical.ExcludedSourceKinds.Contains(ProjectContextSourceKind.ProjectFolder)
            || (canonical.ReferencePolicy?.Count ?? 0) >= ProjectContextReadLimits.MaxReferences
            || canonical.Goals.Concat(canonical.UserInstructions).Any(TaskCredentialPattern.IsMatch))
        {
            return null;
        }

        return CanonicalizeSetup(canonical with
        {
            Goals = canonical.Goals.Select(static text => text.Normalize(NormalizationForm.FormC)).ToArray(),
            UserInstructions = canonical.UserInstructions.Select(static text => text.Normalize(NormalizationForm.FormC)).ToArray(),
        }, requireRawTextBounds: true, out _);
    }

    /// <summary>Tests exact Setup values, including the contents of all collections.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns>Whether both values are present and identical.</returns>
    public static bool SetupValuesEqual(ProjectSetup? left, ProjectSetup? right)
        => left is not null && right is not null
            && left.Goals is not null && right.Goals is not null
            && left.UserInstructions is not null && right.UserInstructions is not null
            && left.PreferredSourceKinds is not null && right.PreferredSourceKinds is not null
            && left.ExcludedSourceKinds is not null && right.ExcludedSourceKinds is not null
            && left.Goals.SequenceEqual(right.Goals, StringComparer.Ordinal)
            && left.UserInstructions.SequenceEqual(right.UserInstructions, StringComparer.Ordinal)
            && left.PreferredSourceKinds.SequenceEqual(right.PreferredSourceKinds)
            && left.ExcludedSourceKinds.SequenceEqual(right.ExcludedSourceKinds)
            && Equals(left.ConversationStartDefaults, right.ConversationStartDefaults)
            && (left.ReferencePolicy is null
                ? right.ReferencePolicy is null
                : right.ReferencePolicy is not null && left.ReferencePolicy.SequenceEqual(right.ReferencePolicy));

    /// <summary>
    /// Validates an <see cref="ArchiveProject"/> command and computes its canonical idempotency
    /// fingerprint.
    /// </summary>
    /// <param name="command">The archive command.</param>
    /// <returns>An accepted or rejected validation result.</returns>
    public static ProjectCommandValidationResult Validate(ArchiveProject command)
    {
        ArgumentNullException.ThrowIfNull(command);

        ProjectCommandValidationResult common = ValidateCommon(command);
        return common.IsAccepted
            ? ProjectCommandValidationResult.AcceptedArchive(ComputeArchiveProjectFingerprint())
            : common;
    }

    /// <summary>
    /// Validates a <see cref="RestoreProject"/> command and computes its canonical idempotency
    /// fingerprint.
    /// </summary>
    /// <param name="command">The restore command.</param>
    /// <returns>An accepted or rejected validation result.</returns>
    public static ProjectCommandValidationResult Validate(RestoreProject command)
    {
        ArgumentNullException.ThrowIfNull(command);

        ProjectCommandValidationResult common = ValidateCommon(command);
        return common.IsAccepted
            ? ProjectCommandValidationResult.AcceptedRestore(ComputeRestoreProjectFingerprint())
            : common;
    }

    /// <summary>
    /// Validates a <see cref="SetProjectFolder"/> command and computes its canonical idempotency
    /// fingerprint.
    /// </summary>
    /// <param name="command">The set-folder command.</param>
    /// <returns>An accepted or rejected validation result.</returns>
    public static ProjectCommandValidationResult Validate(SetProjectFolder command)
    {
        ArgumentNullException.ThrowIfNull(command);

        ProjectCommandValidationResult common = ValidateCommon(command);
        if (!common.IsAccepted)
        {
            return common;
        }

        if (!IsSafeReferenceIdentifier(command.FolderId))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, nameof(command.FolderId));
        }

        if (command.FolderMetadata is null)
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, nameof(command.FolderMetadata));
        }

        bool useRawDisplayName = ContainsFingerprintSeparator(command.FolderMetadata.DisplayName);
        if (useRawDisplayName && command.FolderMetadata.DisplayName!.Length > MaxNameLength)
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, "folderMetadata.displayName");
        }

        if (!IsSafeOptionalMetadata(command.FolderMetadata.DisplayName, MaxNameLength))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, "folderMetadata.displayName");
        }

        string? displayName = string.IsNullOrWhiteSpace(command.FolderMetadata.DisplayName)
            ? null
            : command.FolderMetadata.DisplayName.Trim();

        return ProjectCommandValidationResult.AcceptedFolder(
            ComputeSetProjectFolderFingerprint(
                command.ProjectId.Value,
                command.FolderId.Trim(),
                useRawDisplayName ? command.FolderMetadata.DisplayName : displayName,
                command.ReplacementConfirmed));
    }

    /// <summary>
    /// Validates a <see cref="LinkFileReference"/> command and computes its canonical idempotency
    /// fingerprint.
    /// </summary>
    /// <param name="command">The link-file-reference command.</param>
    /// <returns>An accepted or rejected validation result.</returns>
    public static ProjectCommandValidationResult Validate(LinkFileReference command)
    {
        ArgumentNullException.ThrowIfNull(command);

        ProjectCommandValidationResult common = ValidateCommon(command);
        if (!common.IsAccepted)
        {
            return common;
        }

        if (!IsSafeReferenceIdentifier(command.FileReferenceId))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, nameof(command.FileReferenceId));
        }

        if (!IsSafeReferenceIdentifier(command.FolderId))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, nameof(command.FolderId));
        }

        if (command.FileMetadata is null)
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, nameof(command.FileMetadata));
        }

        bool useRawDisplayName = ContainsFingerprintSeparator(command.FileMetadata.DisplayName);
        if (useRawDisplayName && command.FileMetadata.DisplayName!.Length > MaxNameLength)
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, "fileMetadata.displayName");
        }

        if (!IsSafeOptionalMetadata(command.FileMetadata.DisplayName, MaxNameLength))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, "fileMetadata.displayName");
        }

        string? displayName = string.IsNullOrWhiteSpace(command.FileMetadata.DisplayName)
            ? null
            : command.FileMetadata.DisplayName.Trim();

        return ProjectCommandValidationResult.AcceptedFileLink(
            ComputeLinkFileReferenceFingerprint(
                command.ProjectId.Value,
                command.FileReferenceId.Trim(),
                command.FolderId.Trim(),
                useRawDisplayName ? command.FileMetadata.DisplayName : displayName));
    }

    /// <summary>
    /// Validates an <see cref="UnlinkFileReference"/> command and computes its canonical idempotency
    /// fingerprint.
    /// </summary>
    /// <param name="command">The unlink-file-reference command.</param>
    /// <returns>An accepted or rejected validation result.</returns>
    public static ProjectCommandValidationResult Validate(UnlinkFileReference command)
    {
        ArgumentNullException.ThrowIfNull(command);

        ProjectCommandValidationResult common = ValidateCommon(command);
        if (!common.IsAccepted)
        {
            return common;
        }

        if (!IsSafeReferenceIdentifier(command.FileReferenceId))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, nameof(command.FileReferenceId));
        }

        return ProjectCommandValidationResult.AcceptedFileUnlink(
            ComputeUnlinkFileReferenceFingerprint(
                command.ProjectId.Value,
                command.FileReferenceId.Trim()));
    }

    /// <summary>
    /// Validates a <see cref="LinkMemory"/> command and computes its canonical idempotency fingerprint.
    /// </summary>
    /// <param name="command">The link-memory command.</param>
    /// <returns>An accepted or rejected validation result.</returns>
    public static ProjectCommandValidationResult Validate(LinkMemory command)
    {
        ArgumentNullException.ThrowIfNull(command);

        ProjectCommandValidationResult common = ValidateCommon(command);
        if (!common.IsAccepted)
        {
            return common;
        }

        if (!IsSafeReferenceIdentifier(command.MemoryReferenceId))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, nameof(command.MemoryReferenceId));
        }

        if (command.MemoryMetadata is null)
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, nameof(command.MemoryMetadata));
        }

        bool useRawDisplayName = ContainsFingerprintSeparator(command.MemoryMetadata.DisplayName);
        if (useRawDisplayName && command.MemoryMetadata.DisplayName!.Length > MaxNameLength)
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, "memoryMetadata.displayName");
        }

        if (!IsSafeOptionalMetadata(command.MemoryMetadata.DisplayName, MaxNameLength))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, "memoryMetadata.displayName");
        }

        string? displayName = string.IsNullOrWhiteSpace(command.MemoryMetadata.DisplayName)
            ? null
            : command.MemoryMetadata.DisplayName.Trim();

        return ProjectCommandValidationResult.AcceptedMemoryLink(
            ComputeLinkMemoryFingerprint(
                command.ProjectId.Value,
                command.MemoryReferenceId.Trim(),
                useRawDisplayName ? command.MemoryMetadata.DisplayName : displayName));
    }

    /// <summary>
    /// Validates an <see cref="UnlinkMemory"/> command and computes its canonical idempotency
    /// fingerprint.
    /// </summary>
    /// <param name="command">The unlink-memory command.</param>
    /// <returns>An accepted or rejected validation result.</returns>
    public static ProjectCommandValidationResult Validate(UnlinkMemory command)
    {
        ArgumentNullException.ThrowIfNull(command);

        ProjectCommandValidationResult common = ValidateCommon(command);
        if (!common.IsAccepted)
        {
            return common;
        }

        if (!IsSafeReferenceIdentifier(command.MemoryReferenceId))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, nameof(command.MemoryReferenceId));
        }

        return ProjectCommandValidationResult.AcceptedMemoryUnlink(
            ComputeUnlinkMemoryFingerprint(
                command.ProjectId.Value,
                command.MemoryReferenceId.Trim()));
    }

    /// <summary>
    /// Validates a <see cref="ConfirmProjectResolution"/> command and computes its canonical
    /// idempotency fingerprint.
    /// </summary>
    /// <param name="command">The confirm-resolution command.</param>
    /// <returns>An accepted or rejected validation result.</returns>
    public static ProjectCommandValidationResult Validate(ConfirmProjectResolution command)
    {
        ArgumentNullException.ThrowIfNull(command);

        ProjectCommandValidationResult common = ValidateCommon(command);
        if (!common.IsAccepted)
        {
            return common;
        }

        if (!IsSafeReferenceIdentifier(command.ConversationId))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, nameof(command.ConversationId));
        }

        if (command.SourceProjectId is not null
            && string.Equals(command.SourceProjectId.Value, command.ProjectId.Value, StringComparison.Ordinal))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, nameof(command.SourceProjectId));
        }

        return ProjectCommandValidationResult.AcceptedResolutionConfirmation(
            ComputeConfirmProjectResolutionFingerprint(
                command.ProjectId.Value,
                command.ConversationId.Trim(),
                command.SourceProjectId?.Value));
    }

    /// <summary>
    /// Computes the canonical idempotency fingerprint for a <see cref="CreateProject"/> command using
    /// the Story 1.3 canonical hasher semantics over the spine's equivalence field list.
    /// </summary>
    /// <param name="fingerprintDisplayName">
    /// The display-name fingerprint input: trimmed for separator-free requests, or the bounded raw
    /// accepted value when it contains U+2028/U+2029.
    /// </param>
    /// <returns>A <c>sha256:</c>-prefixed lowercase hex digest.</returns>
    internal static string ComputeIdempotencyFingerprint(string fingerprintDisplayName)
    {
        ArgumentNullException.ThrowIfNull(fingerprintDisplayName);

        // Mirror the spine equivalence list order (ordinal-ascending): project_metadata.display_name,
        // request_schema_version. Lines match the Client hasher's canonical line shape so the two
        // surfaces agree on equivalence.
        string[] lines =
        [
            "operation=CreateProject",
            "field=project_metadata.display_name;present=true;value=s:" + Escape(fingerprintDisplayName),
            "field=request_schema_version;present=true;value=s:" + Escape(RequestSchemaVersion),
        ];

        string canonical = string.Join('\n', lines);
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return "sha256:" + Convert.ToHexString(digest).ToLowerInvariant();
    }

    /// <summary>Computes the canonical setup-update idempotency fingerprint.</summary>
    /// <param name="setup">
    /// The stable setup snapshot used for fingerprinting: canonical for separator-free requests, or
    /// bounded raw goals and user instructions when either collection contains U+2028/U+2029.
    /// </param>
    /// <returns>A <c>sha256:</c>-prefixed lowercase hex digest.</returns>
    internal static string ComputeUpdateProjectSetupFingerprint(ProjectSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);

        string[] lines =
        [
            "operation=UpdateProjectSetup",
            "field=project_setup.conversation_start_defaults.linked_source_policy;present="
                + (setup.ConversationStartDefaults is not null ? "true" : "false")
                + ";value="
                + (setup.ConversationStartDefaults is null
                    ? "omitted"
                    : "s:" + Escape(ToWireValue(setup.ConversationStartDefaults.LinkedSourcePolicy))),
            "field=project_setup.excluded_source_kinds;present=true;value=" + FormatEnumList(setup.ExcludedSourceKinds),
            "field=project_setup.goals;present=true;value=" + FormatStringList(setup.Goals),
            "field=project_setup.preferred_source_kinds;present=true;value=" + FormatEnumList(setup.PreferredSourceKinds),
            "field=project_setup.user_instructions;present=true;value=" + FormatStringList(setup.UserInstructions),
            "field=request_schema_version;present=true;value=s:" + Escape(RequestSchemaVersion),
        ];

        string canonical = string.Join('\n', lines);
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return "sha256:" + Convert.ToHexString(digest).ToLowerInvariant();
    }

    /// <summary>Computes the canonical archive idempotency fingerprint.</summary>
    /// <returns>A <c>sha256:</c>-prefixed lowercase hex digest.</returns>
    internal static string ComputeArchiveProjectFingerprint()
    {
        string[] lines =
        [
            "operation=ArchiveProject",
            "field=archive_intent;present=true;value=s:archive",
            "field=request_schema_version;present=true;value=s:" + Escape(RequestSchemaVersion),
        ];

        string canonical = string.Join('\n', lines);
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return "sha256:" + Convert.ToHexString(digest).ToLowerInvariant();
    }

    /// <summary>Computes the canonical restore idempotency fingerprint.</summary>
    /// <returns>A <c>sha256:</c>-prefixed lowercase hex digest.</returns>
    internal static string ComputeRestoreProjectFingerprint()
    {
        string[] lines =
        [
            "operation=RestoreProject",
            "field=request_schema_version;present=true;value=s:" + Escape(RequestSchemaVersion),
            "field=restore_intent;present=true;value=s:restore",
        ];

        string canonical = string.Join('\n', lines);
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return "sha256:" + Convert.ToHexString(digest).ToLowerInvariant();
    }

    /// <summary>Computes the canonical set-folder idempotency fingerprint.</summary>
    /// <param name="projectId">The route/project identifier.</param>
    /// <param name="folderId">The folder reference identifier.</param>
    /// <param name="displayName">The safe display metadata, or null.</param>
    /// <param name="replacementConfirmed">Whether replacement was explicitly confirmed.</param>
    /// <returns>A <c>sha256:</c>-prefixed lowercase hex digest.</returns>
    internal static string ComputeSetProjectFolderFingerprint(
        string projectId,
        string folderId,
        string? displayName,
        bool replacementConfirmed)
    {
        string[] lines =
        [
            "operation=SetProjectFolder",
            "field=folder_id;present=true;value=s:" + Escape(folderId),
            "field=folder_metadata.display_name;present=" + (displayName is null ? "false;value=omitted" : "true;value=s:" + Escape(displayName)),
            "field=operation;present=true;value=s:set",
            "field=project_id;present=true;value=s:" + Escape(projectId),
            "field=replacement_confirmed;present=true;value=b:" + (replacementConfirmed ? "true" : "false"),
            "field=request_schema_version;present=true;value=s:" + Escape(RequestSchemaVersion),
        ];

        string canonical = string.Join('\n', lines);
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return "sha256:" + Convert.ToHexString(digest).ToLowerInvariant();
    }

    /// <summary>Computes the canonical link-file-reference idempotency fingerprint.</summary>
    /// <param name="projectId">The route/project identifier.</param>
    /// <param name="fileReferenceId">The opaque file-reference identifier.</param>
    /// <param name="folderId">The owning folder reference identifier.</param>
    /// <param name="displayName">The safe display metadata, or null.</param>
    /// <returns>A <c>sha256:</c>-prefixed lowercase hex digest.</returns>
    internal static string ComputeLinkFileReferenceFingerprint(
        string projectId,
        string fileReferenceId,
        string folderId,
        string? displayName)
    {
        string[] lines =
        [
            "operation=LinkFileReference",
            "field=file_metadata.display_name;present=" + (displayName is null ? "false;value=omitted" : "true;value=s:" + Escape(displayName)),
            "field=file_reference_id;present=true;value=s:" + Escape(fileReferenceId),
            "field=folder_id;present=true;value=s:" + Escape(folderId),
            "field=operation;present=true;value=s:link",
            "field=project_id;present=true;value=s:" + Escape(projectId),
            "field=request_schema_version;present=true;value=s:" + Escape(RequestSchemaVersion),
        ];

        string canonical = string.Join('\n', lines);
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return "sha256:" + Convert.ToHexString(digest).ToLowerInvariant();
    }

    /// <summary>Computes the canonical unlink-file-reference idempotency fingerprint.</summary>
    /// <param name="projectId">The route/project identifier.</param>
    /// <param name="fileReferenceId">The opaque file-reference identifier.</param>
    /// <returns>A <c>sha256:</c>-prefixed lowercase hex digest.</returns>
    internal static string ComputeUnlinkFileReferenceFingerprint(string projectId, string fileReferenceId)
    {
        string[] lines =
        [
            "operation=UnlinkFileReference",
            "field=file_reference_id;present=true;value=s:" + Escape(fileReferenceId),
            "field=operation;present=true;value=s:unlink",
            "field=project_id;present=true;value=s:" + Escape(projectId),
            "field=request_schema_version;present=true;value=s:" + Escape(RequestSchemaVersion),
            "field=unlink_intent;present=true;value=s:removeReference",
        ];

        string canonical = string.Join('\n', lines);
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return "sha256:" + Convert.ToHexString(digest).ToLowerInvariant();
    }

    /// <summary>Computes the canonical link-memory idempotency fingerprint.</summary>
    /// <param name="projectId">The route/project identifier.</param>
    /// <param name="memoryReferenceId">The opaque Memories case identifier.</param>
    /// <param name="displayName">The safe display metadata, or null.</param>
    /// <returns>A <c>sha256:</c>-prefixed lowercase hex digest.</returns>
    internal static string ComputeLinkMemoryFingerprint(
        string projectId,
        string memoryReferenceId,
        string? displayName)
    {
        string[] lines =
        [
            "operation=LinkMemory",
            "field=memory_metadata.display_name;present=" + (displayName is null ? "false;value=omitted" : "true;value=s:" + Escape(displayName)),
            "field=memory_reference_id;present=true;value=s:" + Escape(memoryReferenceId),
            "field=operation;present=true;value=s:link",
            "field=project_id;present=true;value=s:" + Escape(projectId),
            "field=request_schema_version;present=true;value=s:" + Escape(RequestSchemaVersion),
        ];

        string canonical = string.Join('\n', lines);
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return "sha256:" + Convert.ToHexString(digest).ToLowerInvariant();
    }

    /// <summary>Computes the canonical unlink-memory idempotency fingerprint.</summary>
    /// <param name="projectId">The route/project identifier.</param>
    /// <param name="memoryReferenceId">The opaque Memories case identifier.</param>
    /// <returns>A <c>sha256:</c>-prefixed lowercase hex digest.</returns>
    internal static string ComputeUnlinkMemoryFingerprint(string projectId, string memoryReferenceId)
    {
        string[] lines =
        [
            "operation=UnlinkMemory",
            "field=memory_reference_id;present=true;value=s:" + Escape(memoryReferenceId),
            "field=operation;present=true;value=s:unlink",
            "field=project_id;present=true;value=s:" + Escape(projectId),
            "field=request_schema_version;present=true;value=s:" + Escape(RequestSchemaVersion),
            "field=unlink_intent;present=true;value=s:removeReference",
        ];

        string canonical = string.Join('\n', lines);
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return "sha256:" + Convert.ToHexString(digest).ToLowerInvariant();
    }

    /// <summary>Computes the fingerprint for the degraded Project Folder creation-pending intent.</summary>
    /// <param name="displayNameIntent">The safe intended display name.</param>
    /// <param name="reasonCode">The stable pending reason code.</param>
    /// <returns>A <c>sha256:</c>-prefixed lowercase hex digest.</returns>
    internal static string ComputeProjectFolderCreationPendingFingerprint(string displayNameIntent, string reasonCode)
    {
        string[] lines =
        [
            "operation=ProjectFolderCreationPending",
            "field=display_name_intent;present=true;value=s:" + Escape(displayNameIntent),
            "field=reason_code;present=true;value=s:" + Escape(reasonCode),
            "field=request_schema_version;present=true;value=s:" + Escape(RequestSchemaVersion),
        ];

        string canonical = string.Join('\n', lines);
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return "sha256:" + Convert.ToHexString(digest).ToLowerInvariant();
    }

    /// <summary>Computes the canonical confirm-resolution idempotency fingerprint.</summary>
    /// <param name="projectId">The confirmed target Project identifier.</param>
    /// <param name="conversationId">The confirmed Conversation identifier.</param>
    /// <param name="sourceProjectId">The optional expected source Project identifier.</param>
    /// <returns>A <c>sha256:</c>-prefixed lowercase hex digest.</returns>
    internal static string ComputeConfirmProjectResolutionFingerprint(
        string projectId,
        string conversationId,
        string? sourceProjectId)
    {
        string[] lines =
        [
            "operation=ConfirmProjectResolution",
            "field=confirmation_intent;present=true;value=s:confirm",
            "field=conversation_id;present=true;value=s:" + Escape(conversationId),
            "field=project_id;present=true;value=s:" + Escape(projectId),
            "field=request_schema_version;present=true;value=s:" + Escape(RequestSchemaVersion),
            "field=resolution_result;present=true;value=s:MultipleCandidates",
            "field=source_project_id;present=" + (string.IsNullOrWhiteSpace(sourceProjectId) ? "false;value=omitted" : "true;value=s:" + Escape(sourceProjectId)),
        ];

        string canonical = string.Join('\n', lines);
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return "sha256:" + Convert.ToHexString(digest).ToLowerInvariant();
    }

    // Escapes the same control/separator characters the Client hasher escapes so the recomputed
    // fingerprint stays byte-identical to the cross-surface contract.
    private static string Escape(string value)
    {
        StringBuilder builder = new(value.Length);
        foreach (char character in value)
        {
            builder.Append(character switch
            {
                '\\' => "\\\\",
                '\t' => "\\t",
                '\r' => "\\r",
                '\n' => "\\n",
                '\u2028' => "\\u2028",
                '\u2029' => "\\u2029",
                ';' => "\\;",
                '=' => "\\=",
                _ when char.IsControl(character) =>
                    "\\u" + ((int)character).ToString("x4", CultureInfo.InvariantCulture),
                _ => character.ToString(),
            });
        }

        return builder.ToString();
    }

    private static bool IsSafeOptionalMetadata(string? value, int maxLength)
        => string.IsNullOrWhiteSpace(value) || (value.Trim().Length <= maxLength && IsSafeMetadata(value));

    /// <summary>Distinguishes unchanged historical Setup events from fully bound task commits.</summary>
    internal static bool HasValidSetupEventBinding(ProjectSetupUpdated update)
    {
        if (update.TaskStepKey is null && update.ExpectedProjectVersion is null && update.CredentialKind is null
            && update.Setup?.ReferencePolicy is null)
        {
            return true;
        }

        return update.Setup is { } setup && update.CredentialKind is { } kind && Enum.IsDefined(kind)
            && update.ExpectedProjectVersion is >= 1 and < long.MaxValue
            && IsSafePersistedEnvelopeIdentifier(update.TaskId)
            && IsSafePersistedEnvelopeIdentifier(update.ActorPrincipalId)
            && update.TaskStepKey == update.TaskId + "/step/1" && update.IdempotencyKey == update.TaskStepKey
            && update.IdempotencyFingerprint is { Length: 71 } hash
            && hash.StartsWith("sha256:", StringComparison.Ordinal)
            && hash.Skip(7).All(static character => char.IsAsciiHexDigitLower(character))
            && SetupValuesEqual(setup, NormalizeTaskSetup(setup));
    }

    /// <summary>Distinguishes unchanged historical archive events from fully bound Durable Task archive commits.</summary>
    /// <param name="archived">The persisted archive event.</param>
    /// <returns><see langword="true"/> when historical fields are absent or when all Durable Task bindings are valid.</returns>
    internal static bool HasValidArchiveEventBinding(ProjectArchived archived)
    {
        if (archived.TaskStepKey is null && archived.ExpectedProjectVersion is null)
        {
            return true;
        }

        return archived.ExpectedProjectVersion is >= 1 and < long.MaxValue
            && IsSafePersistedEnvelopeIdentifier(archived.TaskId)
            && IsSafePersistedEnvelopeIdentifier(archived.ActorPrincipalId)
            && archived.TaskStepKey == archived.TaskId + "/step/1"
            && archived.IdempotencyKey == archived.TaskStepKey
            && archived.IdempotencyFingerprint is { Length: 71 } hash
            && hash.StartsWith("sha256:", StringComparison.Ordinal)
            && hash.Skip(7).All(static character => char.IsAsciiHexDigitLower(character));
    }

    /// <summary>Validates persisted Setup with the canonical command-boundary rules.</summary>
    /// <param name="setup">The persisted Setup to validate.</param>
    /// <returns><see langword="true"/> when every bounded text and enum value is valid.</returns>
    internal static bool IsValidPersistedSetup(ProjectSetup setup)
    {
        if (setup is null)
        {
            return false;
        }

        ProjectSetup? canonical = CanonicalizeSetup(setup, requireRawTextBounds: true, out _);
        return SetupValuesEqual(setup, canonical);
    }

    /// <summary>Validates persisted safe display metadata with the canonical command-boundary rules.</summary>
    /// <param name="value">The optional metadata value.</param>
    /// <param name="maxLength">The canonical maximum length.</param>
    /// <returns><see langword="true"/> when the value is absent or safe and bounded.</returns>
    internal static bool IsSafePersistedMetadata(string? value, int maxLength)
        => value is null
            || (!string.IsNullOrWhiteSpace(value)
                && value.Length <= maxLength
                && string.Equals(value, value.Trim(), StringComparison.Ordinal)
                && IsSafeMetadata(value));

    /// <summary>Validates a persisted foreign reference identifier with the canonical command-boundary rules.</summary>
    /// <param name="value">The persisted reference identifier.</param>
    /// <returns><see langword="true"/> when the identifier is safe and bounded.</returns>
    public static bool IsSafePersistedReferenceIdentifier(string? value)
        => value is not null
            && value.Length <= MaxReferenceIdentifierLength
            && string.Equals(value, value.Trim(), StringComparison.Ordinal)
            && IsSafeReferenceIdentifier(value);

    /// <summary>Validates a persisted Project-owned envelope identifier.</summary>
    /// <param name="value">The persisted identifier.</param>
    /// <returns><see langword="true"/> when the identifier is present, canonical, bounded, and free of control separators.</returns>
    internal static bool IsSafePersistedEnvelopeIdentifier(string? value)
        => value is not null
            && value.Length <= MaxAggregateIdentifierLength
            && string.Equals(value, value.Trim(), StringComparison.Ordinal)
            && IsSafeEnvelopeIdentifier(value);

    private static ProjectCommandValidationResult ValidateCommon(IProjectCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.TenantId))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.Unauthorized, nameof(command.TenantId));
        }

        if (command.ProjectId is null || string.IsNullOrWhiteSpace(command.ProjectId.Value))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, nameof(command.ProjectId));
        }

        if (!IsSafeEnvelopeIdentifier(command.ActorPrincipalId)
            || !IsSafeEnvelopeIdentifier(command.CorrelationId)
            || !IsSafeEnvelopeIdentifier(command.TaskId)
            || !IsSafeEnvelopeIdentifier(command.IdempotencyKey))
        {
            return ProjectCommandValidationResult.Rejected(ProjectResultCode.ValidationFailed, "envelope");
        }

        return ProjectCommandValidationResult.AcceptedArchive("sha256:common-validation");
    }

    private static ProjectSetup? CanonicalizeSetup(
        ProjectSetup setup,
        bool requireRawTextBounds,
        out string? rejectedField)
    {
        rejectedField = null;

        string[]? goals = CanonicalizeTextList(
            setup.Goals,
            "setup.goals",
            requireRawTextBounds,
            out rejectedField);
        if (goals is null)
        {
            return null;
        }

        string[]? instructions = CanonicalizeTextList(
            setup.UserInstructions,
            "setup.userInstructions",
            requireRawTextBounds,
            out rejectedField);
        if (instructions is null)
        {
            return null;
        }

        ProjectContextSourceKind[]? preferred = CanonicalizeSourceKinds(
            setup.PreferredSourceKinds,
            "setup.preferredSourceKinds",
            out rejectedField);
        if (preferred is null)
        {
            return null;
        }

        ProjectContextSourceKind[]? excluded = CanonicalizeSourceKinds(
            setup.ExcludedSourceKinds,
            "setup.excludedSourceKinds",
            out rejectedField);
        if (excluded is null)
        {
            return null;
        }

        if (setup.ConversationStartDefaults is not null
            && !Enum.IsDefined(setup.ConversationStartDefaults.LinkedSourcePolicy))
        {
            rejectedField = "setup.conversationStartDefaults.linkedSourcePolicy";
            return null;
        }

        IReadOnlyList<ProjectSetupReferenceRule>? referencePolicy = null;
        if (setup.ReferencePolicy is { } policy)
        {
            if (policy.Count >= ProjectContextReadLimits.MaxReferences)
            {
                rejectedField = "setup.referencePolicy";
                return null;
            }

            HashSet<(ProjectContextSourceKind Kind, string Id)> observed = [];
            List<ProjectSetupReferenceRule> rules = [];
            foreach (ProjectSetupReferenceRule rule in policy)
            {
                if (rule is null || !Enum.IsDefined(rule.Kind) || !Enum.IsDefined(rule.Disposition)
                    || !IsSafeReferenceIdentifier(rule.ReferenceId)
                    || rule.Kind == ProjectContextSourceKind.ProjectFolder
                        && rule.Disposition == ProjectSetupReferenceDisposition.Exclude
                    || rule.Disposition != ProjectSetupReferenceDisposition.Exclude
                        && rule.Kind != ProjectContextSourceKind.ProjectFolder && excluded.Contains(rule.Kind)
                    || !observed.Add((rule.Kind, rule.ReferenceId.Trim())))
                {
                    rejectedField = "setup.referencePolicy";
                    return null;
                }

                rules.Add(rule with { ReferenceId = rule.ReferenceId.Trim() });
            }

            referencePolicy = rules.Count == 0 ? null
                : rules.OrderBy(static rule => rule.Kind)
                    .ThenBy(static rule => rule.ReferenceId, StringComparer.Ordinal).ToArray();
        }

        return new ProjectSetup(goals, instructions, preferred, excluded, setup.ConversationStartDefaults)
        {
            ReferencePolicy = referencePolicy,
        };
    }

    private static ProjectSetup SnapshotSetup(ProjectSetup setup)
    {
        IReadOnlyList<string>? goals = setup.Goals;
        IReadOnlyList<string>? instructions = setup.UserInstructions;
        IReadOnlyList<ProjectContextSourceKind>? preferred = setup.PreferredSourceKinds;
        IReadOnlyList<ProjectContextSourceKind>? excluded = setup.ExcludedSourceKinds;

        return new(
            goals is null ? null! : goals.ToArray(),
            instructions is null ? null! : instructions.ToArray(),
            preferred is null ? null! : preferred.ToArray(),
            excluded is null ? null! : excluded.ToArray(),
            setup.ConversationStartDefaults)
        {
            ReferencePolicy = setup.ReferencePolicy?.ToArray(),
        };
    }

    private static string[]? CanonicalizeTextList(
        IReadOnlyList<string>? values,
        string field,
        bool requireRawTextBounds,
        out string? rejectedField)
    {
        rejectedField = null;
        if (values is null || values.Count > MaxSetupTextItems)
        {
            rejectedField = field;
            return null;
        }

        List<string> canonical = new(values.Count);
        foreach (string? value in values)
        {
            if (string.IsNullOrWhiteSpace(value)
                || (requireRawTextBounds && value.Length > MaxSetupTextLength)
                || value.Trim().Length > MaxSetupTextLength
                || !IsSafeMetadata(value))
            {
                rejectedField = field;
                return null;
            }

            canonical.Add(value.Trim());
        }

        return canonical.ToArray();
    }

    private static ProjectContextSourceKind[]? CanonicalizeSourceKinds(
        IReadOnlyList<ProjectContextSourceKind>? values,
        string field,
        out string? rejectedField)
    {
        rejectedField = null;
        if (values is null || values.Count > MaxSetupSourceKinds)
        {
            rejectedField = field;
            return null;
        }

        ProjectContextSourceKind[] canonical = values.ToArray();
        if (canonical.Any(static value => !Enum.IsDefined(value)))
        {
            rejectedField = field;
            return null;
        }

        return canonical;
    }

    private static string FormatStringList(IReadOnlyList<string> values)
        => "j:" + JsonSerializer.Serialize(values, CanonicalJsonOptions)
            .Replace("\u2028", "\\u2028", StringComparison.Ordinal)
            .Replace("\u2029", "\\u2029", StringComparison.Ordinal);

    private static string FormatEnumList(IReadOnlyList<ProjectContextSourceKind> values)
        => "j:[" + string.Join(",", values.Select(static value => "\"" + Escape(ToWireValue(value)) + "\"")) + "]";

    private static string ToWireValue(ProjectContextSourceKind value)
        => value switch
        {
            ProjectContextSourceKind.Conversation => "conversation",
            ProjectContextSourceKind.ProjectFolder => "projectFolder",
            ProjectContextSourceKind.FileReference => "fileReference",
            ProjectContextSourceKind.Memory => "memory",
            _ => value.ToString(),
        };

    private static string ToWireValue(LinkedSourcePolicy value)
        => value switch
        {
            LinkedSourcePolicy.None => "none",
            LinkedSourcePolicy.ProjectsOwnedMetadataOnly => "projectsOwnedMetadataOnly",
            LinkedSourcePolicy.AuthorizedReferences => "authorizedReferences",
            _ => value.ToString(),
        };

    private static bool IsSafeMetadata(string value)
    {
        // Normalize before the forbidden-term scan so confusables (NFD-decomposed combiners,
        // invisible format characters) cannot bypass the blocklist.
        string trimmed = value.Trim().Normalize(NormalizationForm.FormC);
        if (trimmed.Any(c => char.IsControl(c) || IsInvisibleFormatChar(c)))
        {
            return false;
        }

        string canonical = trimmed.ToLower(CultureInfo.InvariantCulture);
        return !ForbiddenMetadataSubstrings.Any(term => canonical.Contains(term, StringComparison.Ordinal));
    }

    private static bool IsSafeEnvelopeIdentifier(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        foreach (char c in value)
        {
            if (c is '\u2028' or '\u2029' || char.IsControl(c))
            {
                return false;
            }
        }

        return true;
    }

    private static bool ContainsFingerprintSeparator(string? value)
        => value?.IndexOfAny(['\u2028', '\u2029']) >= 0;

    private static bool ContainsFingerprintSeparator(ProjectSetup setup)
        => (setup.Goals?.Any(ContainsFingerprintSeparator) ?? false)
            || (setup.UserInstructions?.Any(ContainsFingerprintSeparator) ?? false);

    private static bool IsSafeReferenceIdentifier(string? value)
    {
        if (!IsSafeEnvelopeIdentifier(value))
        {
            return false;
        }

        string trimmed = value!.Trim();
        if (trimmed.Length > MaxReferenceIdentifierLength || !char.IsLetterOrDigit(trimmed[0]))
        {
            return false;
        }

        foreach (char c in trimmed)
        {
            if (!char.IsLetterOrDigit(c) && c is not '_' and not '-')
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsInvisibleFormatChar(char c)
        => CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.Format
            || c == '​' // zero-width space
            || c == '‌' // zero-width non-joiner
            || c == '‍' // zero-width joiner
            || c == '﻿'; // BOM / zero-width no-break space
}
