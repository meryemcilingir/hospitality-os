using System.Globalization;

namespace HospitalityOS.Simulation.DemoTemplate;

/// <summary>
/// Fixed facts of the template hotel "Aurora Boutique Hotel" written by <c>scripts/seed/dev-seed.sql</c> (structure,
/// rates, staff). The demo seed only adds operational data, through the API.
/// </summary>
public static class AuroraTemplate
{
    public const string Password = "Aurora-Demo-2026!";
    public const string TimeZoneId = "Europe/Istanbul";
    public const string Currency = "EUR";

    public static readonly Guid TenantId = Guid.Parse("0193c000-0000-7000-8000-000000000001");
    public static readonly Guid PropertyId = Guid.Parse("0193c000-0000-7000-8000-000000000011");

    public static readonly SimulationActor Receptionist = new("reception@aurora.test", Password);
    public static readonly SimulationActor FrontOfficeManager = new("frontoffice@aurora.test", Password);
    public static readonly SimulationActor HousekeepingSupervisor = new("hk.supervisor@aurora.test", Password);
    public static readonly SimulationActor Housekeeper = new("housekeeper@aurora.test", Password);
    public static readonly SimulationActor MaintenanceSupervisor = new("maintenance@aurora.test", Password);

    /// <summary>Key of the frozen demo template made from this hotel (<c>platform.demo_templates</c>, task 2.9).</summary>
    public const string TemplateKey = "aurora";

    public static readonly Guid Bar = Guid.Parse("0193c000-0000-7000-8000-000000000701");
    public static readonly Guid AdvancePurchase = Guid.Parse("0193c000-0000-7000-8000-000000000702");
    public static readonly Guid NonRefundable = Guid.Parse("0193c000-0000-7000-8000-000000000703");

    /// <summary>Room type ids by code (STD …501 to STE …505).</summary>
    public static readonly IReadOnlyDictionary<string, Guid> RoomTypes = new Dictionary<string, Guid>
    {
        ["STD"] = Guid.Parse("0193c000-0000-7000-8000-000000000501"),
        ["SUP"] = Guid.Parse("0193c000-0000-7000-8000-000000000502"),
        ["DLX"] = Guid.Parse("0193c000-0000-7000-8000-000000000503"),
        ["FAM"] = Guid.Parse("0193c000-0000-7000-8000-000000000504"),
        ["STE"] = Guid.Parse("0193c000-0000-7000-8000-000000000505"),
    };

    /// <summary>Maximum guests per room type (dev-seed.sql).</summary>
    public static readonly IReadOnlyDictionary<string, int> MaxOccupancy = new Dictionary<string, int>
    {
        ["STD"] = 2,
        ["SUP"] = 2,
        ["DLX"] = 3,
        ["FAM"] = 4,
        ["STE"] = 3,
    };

    /// <summary>The 42 room numbers, 14 per floor.</summary>
    public static readonly IReadOnlyList<int> Rooms = [.. Enumerable.Range(1, 3).SelectMany(floor => Enumerable.Range(1, 14).Select(room => (floor * 100) + room))];

    public static TimeZoneInfo TimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    /// <summary>The hotel as the simulation sees it.</summary>
    public static HotelProfile Profile { get; } = new(
        TemplateKey, TenantId, PropertyId, TimeZone, Receptionist, FrontOfficeManager, HousekeepingSupervisor, Housekeeper,
        MaintenanceSupervisor, RoomTypes, RoomId, Bar);

    /// <summary>Room id of the seed: <c>0193c000-0000-7000-8001-&lt;number, 12 digits&gt;</c>.</summary>
    public static Guid RoomId(int number) => Guid.Parse("0193c000-0000-7000-8001-" + number.ToString("D12", CultureInfo.InvariantCulture));

    /// <summary>Room type code of a room (layout of the design brief, dev-seed.sql).</summary>
    public static string RoomTypeOf(int number) => number switch
    {
        >= 101 and <= 114 or 201 or 202 => "STD",
        >= 207 and <= 214 or 301 or 302 => "SUP",
        >= 203 and <= 206 or >= 303 and <= 308 => "DLX",
        >= 309 and <= 312 => "FAM",
        _ => "STE",
    };

    /// <summary>The property's local date of an instant.</summary>
    public static DateOnly LocalDate(DateTimeOffset instant) => Profile.LocalDate(instant);

    /// <summary>The instant of a local date and time at the property.</summary>
    public static DateTimeOffset At(DateOnly date, TimeOnly time) => Profile.At(date, time);
}
