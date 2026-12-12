using HospitalityOS.BuildingBlocks.Time;

namespace HospitalityOS.BuildingBlocks.Tests.Time;

/// <summary>
/// Controllable <see cref="IClock"/> for tests. Moves to a shared test-support project once module tests need it.
/// </summary>
public sealed class FakeClock(DateTimeOffset start) : IClock
{
    public DateTimeOffset UtcNow { get; private set; } = start.ToUniversalTime();

    public void Advance(TimeSpan by) => UtcNow = UtcNow.Add(by);

    public void Set(DateTimeOffset now) => UtcNow = now.ToUniversalTime();
}
