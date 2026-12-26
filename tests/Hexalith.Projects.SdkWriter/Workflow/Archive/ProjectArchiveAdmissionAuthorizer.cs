// <copyright file="ProjectArchiveAdmissionAuthorizer.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
using Hexalith.EventStore.DomainService.DurableTasks;

namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Binds EventStore's <see cref="DurableTaskAdmission"/> confirmation and admission checks to the exact authenticated archive scope and confirmation binding digest.</summary>
/// <param name="authorize">The scope-specific authorization and confirmation-binding callback.</param>
internal sealed class ProjectArchiveAdmissionAuthorizer(
    Func<DurableTaskScope, string, CancellationToken, ValueTask<DurableTaskAdmissionAuthority>> authorize) : IDurableTaskAdmissionAuthorizer
{
    /// <inheritdoc />
    public ValueTask<DurableTaskAdmissionAuthority> AuthorizeAsync(
        DurableTaskScope scope,
        string requestSha256,
        CancellationToken cancellationToken)
        => authorize(scope, requestSha256, cancellationToken);
}
#endif
