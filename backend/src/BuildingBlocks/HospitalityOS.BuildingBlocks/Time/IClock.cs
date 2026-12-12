namespace HospitalityOS.BuildingBlocks.Time;

/// <summary>
/// The only source of "now" in the application. Static <c>DateTime.Now</c>/<c>UtcNow</c> is not allowed,
/// so tests and the demo simulator can control time.
/// </summary>
/// <remarks>
/// This is calendar time in UTC. Hotel business logic (folio entries, room charges, no-shows, KPIs) uses the
/// property's <em>business date</em> instead, which only changes when night audit completes (F8).
/// </remarks>
public interface IClock
{
    /// <summary>Current instant, always with offset zero (UTC).</summary>
    DateTimeOffset UtcNow { get; }
}
