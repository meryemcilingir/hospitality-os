namespace HospitalityOS.BuildingBlocks.Time;

/// <summary>Production <see cref="IClock"/> backed by a BCL <see cref="TimeProvider"/>.</summary>
public sealed class SystemClock(TimeProvider timeProvider) : IClock
{
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    public SystemClock()
        : this(TimeProvider.System)
    {
    }

    public DateTimeOffset UtcNow => _timeProvider.GetUtcNow();
}
