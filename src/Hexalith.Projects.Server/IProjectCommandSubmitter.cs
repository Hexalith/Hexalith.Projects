// <copyright file="IProjectCommandSubmitter.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server;

using System;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.Projects.Contracts.Commands;

/// <summary>
/// Submits a validated <see cref="CreateProject"/> command through the EventStore command pipeline
/// (persist-then-publish). This thin abstraction keeps the endpoint's tenant-guard + 202/safe-denial
/// mapping testable at Tier-2 with an in-memory fake, while the production binding wraps the
/// EventStore gateway client (the only Dapr-backed infrastructure boundary).
/// </summary>
public interface IProjectCommandSubmitter
{
    /// <summary>Submits the create command and returns the accept/replay/denial outcome.</summary>
    /// <param name="command">The validated create command.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The submission outcome.</returns>
    Task<ProjectCommandSubmissionResult> SubmitCreateProjectAsync(CreateProject command, CancellationToken cancellationToken = default);

    /// <summary>Submits the setup update command and returns the accept/replay/denial outcome.</summary>
    /// <param name="command">The validated setup update command.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The submission outcome.</returns>
    Task<ProjectCommandSubmissionResult> SubmitUpdateProjectSetupAsync(UpdateProjectSetup command, CancellationToken cancellationToken = default);

    /// <summary>Submits the archive command and returns the accept/replay/denial outcome.</summary>
    /// <param name="command">The validated archive command.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The submission outcome.</returns>
    Task<ProjectCommandSubmissionResult> SubmitArchiveProjectAsync(ArchiveProject command, CancellationToken cancellationToken = default);

    /// <summary>Submits the restore command and returns the accept/replay/denial outcome.</summary>
    /// <param name="command">The validated restore command.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The submission outcome.</returns>
    Task<ProjectCommandSubmissionResult> SubmitRestoreProjectAsync(RestoreProject command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return Task.FromResult(new ProjectCommandSubmissionResult(ProjectCommandSubmissionOutcome.Unavailable, command.CorrelationId));
    }

    /// <summary>Submits the set-folder command and returns the accept/replay/denial outcome.</summary>
    /// <param name="command">The validated set-folder command.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The submission outcome.</returns>
    Task<ProjectCommandSubmissionResult> SubmitSetProjectFolderAsync(SetProjectFolder command, CancellationToken cancellationToken = default);

    /// <summary>Submits the link-file-reference command and returns the accept/replay/denial outcome.</summary>
    /// <param name="command">The validated link-file-reference command.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The submission outcome.</returns>
    Task<ProjectCommandSubmissionResult> SubmitLinkFileReferenceAsync(LinkFileReference command, CancellationToken cancellationToken = default);

    /// <summary>Submits the unlink-file-reference command and returns the accept/replay/denial outcome.</summary>
    /// <param name="command">The validated unlink-file-reference command.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The submission outcome.</returns>
    Task<ProjectCommandSubmissionResult> SubmitUnlinkFileReferenceAsync(UnlinkFileReference command, CancellationToken cancellationToken = default);

    /// <summary>Submits the link-memory command and returns the accept/replay/denial outcome.</summary>
    /// <param name="command">The validated link-memory command.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The submission outcome.</returns>
    Task<ProjectCommandSubmissionResult> SubmitLinkMemoryAsync(LinkMemory command, CancellationToken cancellationToken = default);

    /// <summary>Submits the unlink-memory command and returns the accept/replay/denial outcome.</summary>
    /// <param name="command">The validated unlink-memory command.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The submission outcome.</returns>
    Task<ProjectCommandSubmissionResult> SubmitUnlinkMemoryAsync(UnlinkMemory command, CancellationToken cancellationToken = default);

    /// <summary>Submits the confirm-resolution command and returns the accept/replay/denial outcome.</summary>
    /// <param name="command">The validated confirm-resolution command.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The submission outcome.</returns>
    Task<ProjectCommandSubmissionResult> SubmitConfirmProjectResolutionAsync(
        ConfirmProjectResolution command,
        CancellationToken cancellationToken = default);
}
