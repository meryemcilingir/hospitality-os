using HospitalityOS.BuildingBlocks.Time;

namespace HospitalityOS.Testing.Time;

/// <summary>Controllable <see cref="IClock"/> for unit and module tests.</summary>
public sealed class FakeClock(DateTimeOffset start) : IClock
{
    public DateTimeOffset UtcNow { get; private set; } = start.ToUniversalTime();

    public void Advance(TimeSpan by) => UtcNow = UtcNow.Add(by);

    public void Set(DateTimeOffset now) => UtcNow = now.ToUniversalTime();
}
