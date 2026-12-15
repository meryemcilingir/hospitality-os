namespace HospitalityOS.Simulation;

/// <summary>
/// A hotel the simulation acts in: its tenant and property, the staff it signs in as, its room types and rooms, and the
/// local time of the property. <see cref="HotelOperations"/> works for any profile; the demo templates
/// (<see cref="DemoTemplate.AuroraTemplate"/>, <see cref="DemoTemplate.HarborTemplate"/>) define one each.
/// </summary>
public sealed record HotelProfile(
    string Key,
    Guid TenantId,
    Guid PropertyId,
    TimeZoneInfo TimeZone,
    SimulationActor Receptionist,
    SimulationActor FrontOfficeManager,
    SimulationActor HousekeepingSupervisor,
    SimulationActor Housekeeper,
    SimulationActor MaintenanceSupervisor,
    IReadOnlyDictionary<string, Guid> RoomTypes,
    Func<int, Guid> RoomId,
    Guid BestAvailableRate)
{
    /// <summary>The property's local date of an instant.</summary>
    public DateOnly LocalDate(DateTimeOffset instant) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, TimeZone).DateTime);

    /// <summary>The instant of a local date and time at the property.</summary>
    public DateTimeOffset At(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, TimeZone.GetUtcOffset(local)).ToUniversalTime();
    }
}
