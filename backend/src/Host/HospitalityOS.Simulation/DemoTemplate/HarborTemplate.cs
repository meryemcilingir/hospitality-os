using System.Globalization;

namespace HospitalityOS.Simulation.DemoTemplate;

/// <summary>
/// Fixed facts of "Harbor City Hotel", the second demo hotel (task 2.9, owner 2026-12-15): its own tenant, written by
/// <c>scripts/seed/dev-seed.sql</c> (structure, rates, staff) — 24 rooms on three floors, three room types, London time,
/// GBP, its own accent colour. The demo seed plays a short history for it through the API; every sandbox gets a clone of
/// it as the sibling tenant of the Tenant Isolation Playground.
/// </summary>
public static class HarborTemplate
{
    public const string Password = AuroraTemplate.Password;
    public const string TimeZoneId = "Europe/London";
    public const string Currency = "GBP";

    /// <summary>Key of the frozen demo template made from this hotel (<c>platform.demo_templates</c>).</summary>
    public const string TemplateKey = "harbor";

    /// <summary>Days of history a fresh Harbor plays before today.</summary>
    public const int HistoryDays = 7;

    public static readonly Guid TenantId = Guid.Parse("0193c000-0000-7000-8002-000000000001");
    public static readonly Guid PropertyId = Guid.Parse("0193c000-0000-7000-8002-000000000011");
    public static readonly Guid Bar = Guid.Parse("0193c000-0000-7000-8002-000000000701");

    public static readonly SimulationActor Receptionist = new("reception@harbor.test", Password);
    public static readonly SimulationActor FrontOfficeManager = new("frontoffice@harbor.test", Password);
    public static readonly SimulationActor HousekeepingSupervisor = new("hk.supervisor@harbor.test", Password);
    public static readonly SimulationActor Housekeeper = new("housekeeper@harbor.test", Password);
    public static readonly SimulationActor MaintenanceSupervisor = new("maintenance@harbor.test", Password);

    /// <summary>Room type ids by code: Classic ×14, Harbour View ×8, Loft ×2.</summary>
    public static readonly IReadOnlyDictionary<string, Guid> RoomTypes = new Dictionary<string, Guid>
    {
        ["CLS"] = Guid.Parse("0193c000-0000-7000-8002-000000000501"),
        ["HBV"] = Guid.Parse("0193c000-0000-7000-8002-000000000502"),
        ["LFT"] = Guid.Parse("0193c000-0000-7000-8002-000000000503"),
    };

    public static TimeZoneInfo TimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    public static HotelProfile Profile { get; } = new(
        TemplateKey, TenantId, PropertyId, TimeZone, Receptionist, FrontOfficeManager, HousekeepingSupervisor, Housekeeper,
        MaintenanceSupervisor, RoomTypes, RoomId, Bar);

    /// <summary>Guest names of Harbor's bookings (different from Aurora's, so the two hotels are told apart at a glance).</summary>
    public static readonly IReadOnlyList<(string First, string Last)> GuestNames =
    [
        ("Eleanor", "Whitfield"), ("Rhys", "Morgan"), ("Priya", "Shah"), ("Callum", "Fraser"), ("Imogen", "Clarke"),
        ("Tariq", "Hussain"), ("Freya", "Lindsay"), ("Owen", "Pritchard"), ("Niamh", "Gallagher"), ("Harvey", "Bennett"),
        ("Aisha", "Okafor"), ("George", "Atkinson"), ("Martha", "Doyle"), ("Kofi", "Mensah"), ("Lily", "Hargreaves"),
    ];

    /// <summary>Room id of the seed: <c>0193c000-0000-7000-8003-&lt;number, 12 digits&gt;</c>.</summary>
    public static Guid RoomId(int number) => Guid.Parse("0193c000-0000-7000-8003-" + number.ToString("D12", CultureInfo.InvariantCulture));
}
