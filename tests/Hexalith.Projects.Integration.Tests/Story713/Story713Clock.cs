// <copyright file="Story713Clock.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.Integration.Tests.Story713;

/// <summary>Deterministic controllable UTC clock for Story 7.13 confirmation-expiry and lease-expiry tests.</summary>
/// <param name="start">The initial UTC timestamp.</param>
internal sealed class Story713Clock(DateTimeOffset start) : TimeProvider
{
    private long _ticks = start.UtcTicks;

    /// <summary>Advances the clock past the 30-second worker lease duration.</summary>
    public void ExpireLease() => Advance(TimeSpan.FromSeconds(31));

    /// <summary>Advances the clock by the specified duration.</summary>
    /// <param name="duration">The positive duration to add.</param>
    public void Advance(TimeSpan duration) => Interlocked.Add(ref _ticks, duration.Ticks);

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _ticks), TimeSpan.Zero);
}
#endif
