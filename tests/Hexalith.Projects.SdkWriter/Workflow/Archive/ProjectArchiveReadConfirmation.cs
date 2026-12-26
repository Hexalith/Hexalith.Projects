// <copyright file="ProjectArchiveReadConfirmation.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
using Hexalith.Projects.ArchiveCompletion;

namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Executes the internal authorized archive completion read with exact committed-intent and active-lease checks.</summary>
/// <param name="request">The expected archive scope and structural reference digest recovered from committed admission.</param>
/// <param name="authorize">Verifies persisted binding, active fence, and current original-actor authority before and after reading persisted state.</param>
/// <param name="cancellationToken">The worker cancellation token.</param>
/// <returns>Content-free confirmation proof or safe refusal outcome.</returns>
internal delegate Task<ProjectArchiveReadResult> ProjectArchiveReadConfirmation(
    ProjectArchiveReadRequest request,
    Func<CancellationToken, ValueTask<ProjectArchiveReadOutcome?>> authorize,
    CancellationToken cancellationToken);
#endif
