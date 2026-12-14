using HospitalityOS.BuildingBlocks.Time;

namespace HospitalityOS.Simulation;

/// <summary>
/// A virtual <see cref="IClock"/>: real time plus an offset. Setting a virtual instant keeps time running from there, so
/// retries with back-off, token lifetimes and lease timeouts behave as in real life. It never moves backwards: setting an
/// earlier instant than the current virtual "now" is ignored (events stay in causal order).
/// </summary>
/// <remarks>
/// Only for the separate <c>seed-demo</c> process mode in Development (<see cref="SeedDemoMode"/>) and for tests; the
/// Hotel Day Simulator (task 3.11) builds on it.
/// </remarks>
public sealed class VirtualClock(TimeProvider realTime) : IClock
{
    private long _offsetTicks;

    public VirtualClock()
        : this(TimeProvider.System)
    {
    }

    public DateTimeOffset UtcNow => realTime.GetUtcNow().AddTicks(Interlocked.Read(ref _offsetTicks));

    /// <summary>The real instant (no offset).</summary>
    public DateTimeOffset RealUtcNow => realTime.GetUtcNow();

    /// <summary>Moves virtual time to <paramref name="instant"/> unless that is earlier than the current virtual time.</summary>
    public void AdvanceTo(DateTimeOffset instant)
    {
        var now = UtcNow;
        if (instant > now)
        {
            Interlocked.Add(ref _offsetTicks, (instant - now).Ticks);
        }
    }

    /// <summary>Starts virtual time at <paramref name="instant"/> (may be in the past): use before the first step only.</summary>
    public void StartAt(DateTimeOffset instant) => Interlocked.Exchange(ref _offsetTicks, (instant - realTime.GetUtcNow()).Ticks);

    /// <summary>Back to real time (offset 0); virtual time never ran ahead of real time, so this is a step forward.</summary>
    public void ResetToRealTime() => Interlocked.Exchange(ref _offsetTicks, 0);
}
