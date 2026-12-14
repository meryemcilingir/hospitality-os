namespace HospitalityOS.Simulation.DemoTemplate;

/// <summary>A guest's booking in the plan. <see cref="Room"/> is where the guest will sleep (assigned on the arrival day,
/// or at booking when <see cref="AssignAtBooking"/>); <see langword="null"/> for reservations that are never assigned.</summary>
public sealed record PlannedReservation(
    int Index,
    string RoomType,
    int? Room,
    DateOnly BookedOn,
    DateOnly Arrival,
    DateOnly Departure,
    string FirstName,
    string LastName,
    string Language,
    int VipLevel,
    string Source,
    Guid RatePlanId,
    int Adults,
    int Children,
    TimeOnly? ExpectedArrivalTime,
    bool AssignAtBooking,
    bool AssignOnArrivalDay,
    DateOnly? CancelOn);

/// <summary>An out-of-order or out-of-service period the maintenance supervisor starts on <see cref="StartOn"/>.</summary>
public sealed record PlannedPeriod(int Room, string State, DateOnly StartOn, DateOnly? Until, string Reason, string Category);

/// <summary>
/// The demo template's history and today's picture (design-tokens.md §6, Command Center), relative to the day the seed
/// runs (<see cref="Today"/>): bookings over the 30 days before and after, the rooms' states at the end, OOO/OOS periods
/// and the conflict on room 108. Deterministic: the same <see cref="Today"/> gives the same plan.
/// </summary>
public sealed class DemoTemplatePlan
{
    public const int HistoryDays = 30;

    // ---- Today's picture (42 rooms): 30 occupied / 12 vacant. ----

    /// <summary>In house and staying on (24): each becomes Dirty with a stayover task when the business date reaches today.</summary>
    public static readonly IReadOnlyList<int> Stayovers =
        [102, 103, 104, 106, 107, 111, 114, 201, 203, 204, 205, 206, 207, 209, 212, 213, 214, 301, 302, 304, 306, 307, 310, 313];

    /// <summary>In house, due out today (6): "Expected departures 6".</summary>
    public static readonly IReadOnlyList<int> DueOutToday = [105, 110, 202, 211, 303, 309];

    /// <summary>Checked out earlier today (5); 308 at 14:10 and inspected at 14:48 (design brief).</summary>
    public static readonly IReadOnlyList<int> DepartedToday = [101, 112, 208, 210, 308];

    /// <summary>Vacant since before today (7): 108 and 312 are out of order.</summary>
    public static readonly IReadOnlyList<int> VacantBefore = [108, 109, 113, 305, 311, 312, 314];

    /// <summary>Arrivals of today with a room assigned (5 of the 8): 208 is still dirty, Amelia Foster due at 15:20.</summary>
    public static readonly IReadOnlyList<int> AssignedArrivals = [113, 208, 305, 308, 314];

    /// <summary>Arrivals of today without a room yet (3 of the 8), by room type; the room is only the plan's capacity.</summary>
    public static readonly IReadOnlyList<(string Type, int Room)> UnassignedArrivals = [("STD", 109), ("SUP", 210), ("FAM", 311)];

    // Housekeeping today (Dirty 6, Cleaning 4, Clean 20, Inspected 12).
    public static readonly IReadOnlyList<int> StayoversNotStarted = [102, 204, 206];
    public static readonly IReadOnlyList<int> StayoversInProgress = [103, 207, 301];
    public static readonly IReadOnlyList<int> DeparturesInProgress = [112];
    public static readonly IReadOnlyList<int> DeparturesNotStarted = [101, 208, 210];

    /// <summary>Rooms whose last departure clean is finished but not inspected (Clean, not Inspected).</summary>
    public static readonly IReadOnlyDictionary<int, int> UninspectedDepartureDaysBeforeToday = new Dictionary<int, int> { [108] = 2, [311] = 1 };

    private static readonly string[] _firstNames =
    [
        "Olivia", "Noah", "Mia", "Leon", "Sofia", "Elias", "Hannah", "Mateo", "Clara", "Jonas", "Elif", "Can", "Zeynep", "Emir",
        "Anna", "Ivan", "Yasmin", "Omar", "Chloe", "Lukas", "Isabella", "Felix", "Maya", "Arda", "Nina", "Paul", "Lea",
        "Tomas", "Aylin", "Samuel", "Grace", "Viktor", "Laila", "Marco", "Ines", "Hugo", "Selin", "Oskar", "Julia", "Karim",
    ];

    private static readonly string[] _lastNames =
    [
        "Becker", "Novak", "Rossi", "Schmidt", "Petrov", "Haddad", "Larsen", "Fischer", "Moreau", "Yıldız", "Demir", "Kovač",
        "Ivanova", "Weber", "Nilsen", "Costa", "Hoffmann", "Wagner", "Bauer", "Aksoy", "Romano", "Lindqvist", "Sokolov",
        "Mansour", "Keller", "Dubois", "Kaya", "Bianchi", "Olsen", "Vogel", "Morgan", "Hayes", "Brooks", "Reed", "Carter",
    ];

    private static readonly string[] _languages = ["en", "en", "en", "de", "de", "tr", "tr", "ru", "ar"];
    private static readonly string[] _sources = ["Direct", "Direct", "Ota", "Ota", "Ota", "Phone"];

    private readonly List<PlannedReservation> _reservations = [];
    private readonly Random _random = new(20261214);

    private DemoTemplatePlan(DateOnly today)
    {
        Today = today;
        HistoryStart = today.AddDays(-HistoryDays);
        Build();
    }

    public DateOnly Today { get; }

    /// <summary>The first business date of the history (today − 30).</summary>
    public DateOnly HistoryStart { get; }

    public IReadOnlyList<PlannedReservation> Reservations => _reservations;

    public IReadOnlyList<PlannedPeriod> Periods { get; private set; } = [];

    public static DemoTemplatePlan Create(DateOnly today) => new(today);

    private void Build()
    {
        var today = Today;
        foreach (var room in AuroraTemplate.Rooms)
        {
            // The stay that decides today's picture.
            (DateOnly Arrival, DateOnly Departure) current;
            if (Stayovers.Contains(room))
            {
                current = (today.AddDays(-Next(1, 6)), today.AddDays(Next(1, 5)));
            }
            else if (DueOutToday.Contains(room) || DepartedToday.Contains(room))
            {
                current = (today.AddDays(-Next(1, 6)), today);
            }
            else
            {
                var departure = room switch
                {
                    108 => today.AddDays(-2),
                    311 => today.AddDays(-1),
                    312 => today.AddDays(-Next(3, 6)),
                    _ => today.AddDays(-Next(2, 6)),
                };
                current = (departure.AddDays(-Next(2, 5)), departure);
            }

            var name = room switch
            {
                204 => ("Daniel", "Moore", "en", 1),
                207 => ("Emma", "Wallace", "en", 0),
                _ => RandomGuest(),
            };
            Add(room, current.Arrival, current.Departure, name, assignAtBooking: false, assignOnArrivalDay: true);

            // Earlier guests of the room within the history window.
            var before = current.Arrival;
            for (var earlier = 0; earlier < 2; earlier++)
            {
                if (earlier == 1 && _random.NextDouble() > 0.15)
                {
                    break;
                }

                var departure = before.AddDays(-Next(1, 4));
                var arrival = departure.AddDays(-Next(2, 6));
                if (arrival < HistoryStart)
                {
                    break;
                }

                Add(room, arrival, departure, RandomGuest(), assignAtBooking: false, assignOnArrivalDay: true);
                before = arrival;
            }
        }

        // Today's arrivals: five with a room, three without (the front desk still has to assign them).
        foreach (var room in AssignedArrivals)
        {
            var guest = room == 208 ? ("Amelia", "Foster", "en", 0) : RandomGuest();
            var eta = room == 208 ? new TimeOnly(15, 20) : new TimeOnly(Next(14, 20), Next(0, 3) * 15);
            Add(room, today, today.AddDays(Next(1, 4)), guest, assignAtBooking: false, assignOnArrivalDay: true, eta);
        }

        foreach (var (_, room) in UnassignedArrivals)
        {
            Add(room, today, today.AddDays(Next(1, 3)), RandomGuest(), assignAtBooking: false, assignOnArrivalDay: false, new TimeOnly(Next(16, 21), 0));
        }

        // Tomorrow: Lucas Price booked into 108 before it went out of order — the conflict of the design brief.
        Add(108, today.AddDays(1), today.AddDays(3), ("Lucas", "Price", "en", 0), assignAtBooking: true, assignOnArrivalDay: true, bookedOn: today.AddDays(-5));

        // Future bookings (type only; rooms are assigned on the arrival day), after each room's last planned guest and
        // outside the out-of-order periods.
        foreach (var room in AuroraTemplate.Rooms)
        {
            if (_random.NextDouble() > 0.7)
            {
                continue;
            }

            var free = _reservations.Where(reservation => reservation.Room == room).Max(reservation => reservation.Departure);
            free = room switch
            {
                108 => Max(free, today.AddDays(4)),
                312 => Max(free, today.AddDays(6)),
                _ => Max(free, today.AddDays(1)),
            };
            var arrival = free.AddDays(Next(0, 6));
            var departure = arrival.AddDays(Next(1, 5));
            if (departure <= today.AddDays(HistoryDays))
            {
                Add(room, arrival, departure, RandomGuest(), assignAtBooking: false, assignOnArrivalDay: false);
            }
        }

        // Three bookings that were cancelled again (flexible rate, inside the free period).
        foreach (var (type, offset) in new[] { ("DLX", 12), ("STE", 18), ("STD", 21) })
        {
            var arrival = today.AddDays(offset);
            _reservations.Add(Reservation(type, null, today.AddDays(-12), arrival, arrival.AddDays(2), RandomGuest(), AuroraTemplate.Bar, null, false, false, today.AddDays(-4)));
        }

        Periods =
        [
            new PlannedPeriod(312, "OutOfOrder", today.AddDays(-2), today.AddDays(6), "Air conditioning unit replaced", "Hvac"),
            new PlannedPeriod(108, "OutOfOrder", today.AddDays(-1), today.AddDays(4), "Water leak under the bathroom sink", "Plumbing"),
            new PlannedPeriod(213, "OutOfService", today.AddDays(-1), null, "Minibar fridge not cooling", "Electrical"),
        ];
    }

    private void Add(
        int room,
        DateOnly arrival,
        DateOnly departure,
        (string First, string Last, string Language, int Vip) guest,
        bool assignAtBooking,
        bool assignOnArrivalDay,
        TimeOnly? eta = null,
        DateOnly? bookedOn = null)
    {
        var lead = Next(0, 21);
        var booked = bookedOn ?? Max(HistoryStart, Min(arrival, arrival.AddDays(-lead)));
        var plan = _random.NextDouble() switch
        {
            < 0.7 => AuroraTemplate.Bar,
            < 0.85 => AuroraTemplate.AdvancePurchase,
            _ => AuroraTemplate.NonRefundable,
        };
        if (guest is ("Daniel", "Moore", _, _))
        {
            plan = AuroraTemplate.Bar; // design brief: 204 Deluxe at EUR 142 a night
        }

        _reservations.Add(Reservation(AuroraTemplate.RoomTypeOf(room), room, booked, arrival, departure, guest, plan, eta, assignAtBooking, assignOnArrivalDay, null));
    }

    private PlannedReservation Reservation(
        string type,
        int? room,
        DateOnly bookedOn,
        DateOnly arrival,
        DateOnly departure,
        (string First, string Last, string Language, int Vip) guest,
        Guid ratePlan,
        TimeOnly? eta,
        bool assignAtBooking,
        bool assignOnArrivalDay,
        DateOnly? cancelOn)
    {
        var capacity = AuroraTemplate.MaxOccupancy[type];
        var adults = capacity >= 2 && _random.NextDouble() < 0.7 ? 2 : 1;
        var children = type == "FAM" ? Next(0, 2) : 0;
        return new PlannedReservation(
            _reservations.Count + 1,
            type,
            room,
            bookedOn,
            arrival,
            departure,
            guest.First,
            guest.Last,
            guest.Language,
            guest.Vip,
            _sources[_random.Next(_sources.Length)],
            ratePlan,
            adults,
            children,
            eta,
            assignAtBooking,
            assignOnArrivalDay,
            cancelOn);
    }

    private (string First, string Last, string Language, int Vip) RandomGuest() =>
        (_firstNames[_random.Next(_firstNames.Length)],
            _lastNames[_random.Next(_lastNames.Length)],
            _languages[_random.Next(_languages.Length)],
            _random.NextDouble() < 0.06 ? 1 : 0);

    /// <summary>Inclusive bounds.</summary>
    private int Next(int min, int max) => _random.Next(min, max + 1);

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;
}
