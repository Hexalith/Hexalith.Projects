// <copyright file="ProjectCommandSubmissionOutcome.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server;

/// <summary>The outcome category of a command submission through the EventStore command pipeline.</summary>
public enum ProjectCommandSubmissionOutcome
{
    /// <summary>The command was accepted for asynchronous processing (202).</summary>
    Accepted,

    /// <summary>The command was a logical idempotent replay (202, idempotentReplay=true).</summary>
    IdempotentReplay,

    /// <summary>The same idempotency key was reused with a non-equivalent payload (409).</summary>
    IdempotencyConflict,

    /// <summary>Input validation failed (400).</summary>
    ValidationFailed,

    /// <summary>The caller is not authorized / the resource is not visible — surface as safe-denial 404.</summary>
    Denied,

    /// <summary>An infrastructure boundary was unavailable — surface as retryable 503.</summary>
    Unavailable,
}
