namespace FinSight.Infrastructure.Tests.Helpers;

public sealed class ManualTimeProvider(
    DateTimeOffset initialTime)
    : TimeProvider
{
    private long _utcTicks = initialTime.UtcTicks;

    public override DateTimeOffset GetUtcNow()
    {
        return new DateTimeOffset(
            Interlocked.Read(ref _utcTicks),
            TimeSpan.Zero);
    }

    public void Advance(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(duration));
        }

        Interlocked.Add(
            ref _utcTicks,
            duration.Ticks);
    }
}
