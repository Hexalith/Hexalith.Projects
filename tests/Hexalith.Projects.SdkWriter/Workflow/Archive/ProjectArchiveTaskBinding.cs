// <copyright file="ProjectArchiveTaskBinding.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Private archive workflow intent persisted inside EventStore's bounded private intent CAS boundary. Never exposed on public status, progress, cancellation, conflict, or audit surfaces.</summary>
/// <param name="Target">The original actor, Tenant, Project, Folder, claim generation, and expected version.</param>
/// <param name="CallerRole">The admitting caller role.</param>
/// <param name="Surface">The admitting interactive surface.</param>
/// <param name="ExpectedReferencesSha256">Canonical structural digest of the Project's references bound at admission.</param>
/// <param name="PreviewDigest">Lowercase SHA-256 digest of the confirmed server Preview.</param>
internal sealed record ProjectArchiveTaskBinding(
    ProjectArchiveTaskTarget Target,
    ProjectArchiveCallerRole CallerRole,
    ProjectArchiveSurface Surface,
    string ExpectedReferencesSha256,
    string PreviewDigest);
#endif
