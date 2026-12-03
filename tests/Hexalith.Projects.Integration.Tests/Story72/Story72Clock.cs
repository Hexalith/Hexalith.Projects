#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.Integration.Tests.Story72;

internal sealed class Story72Clock(DateTimeOffset start) : TimeProvider
{
    private long _ticks = start.UtcTicks;

    public void ExpireLease() => Interlocked.Add(ref _ticks, TimeSpan.FromSeconds(31).Ticks);

    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _ticks), TimeSpan.Zero);
}
#endif
