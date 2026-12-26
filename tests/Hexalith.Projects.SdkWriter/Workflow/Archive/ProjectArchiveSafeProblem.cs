// <copyright file="ProjectArchiveSafeProblem.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Retained v1 <c>SafeProblem</c> error envelope returned when a legacy Boolean archive confirmation request reaches the SDK writer adapter.</summary>
/// <param name="Type">The RFC 9457 problem type URI.</param>
/// <param name="Title">The safe problem title.</param>
/// <param name="Status">The HTTP status code (409 for <c>RequestPreview</c>).</param>
/// <param name="Category">The safe error category.</param>
/// <param name="Code">The canonical error code (<c>RequestPreview</c>).</param>
/// <param name="Message">The safe, metadata-only explanatory message.</param>
/// <param name="CorrelationId">The sanitized correlation identifier, if supplied.</param>
/// <param name="Retryable">Whether automatic blind retry is permitted (false).</param>
/// <param name="ClientAction">The safe client recovery directive (<c>request_preview</c>).</param>
/// <param name="Details">Safe metadata details containing <c>visibility: metadata_only</c>.</param>
public sealed record ProjectArchiveSafeProblem(
    string Type,
    string Title,
    int Status,
    string Category,
    string Code,
    string Message,
    string? CorrelationId,
    bool Retryable,
    string ClientAction,
    IReadOnlyDictionary<string, string> Details);
#endif
