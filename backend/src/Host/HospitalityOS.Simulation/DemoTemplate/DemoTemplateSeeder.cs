using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace HospitalityOS.Simulation.DemoTemplate;

/// <summary>What a seed run did.</summary>
public enum DemoSeedOutcome
{
    /// <summary>A fresh hotel: 30 days of history played up to today's picture.</summary>
    Created,

    /// <summary>Seeded on an earlier day: the missing days were played (night audits included) up to today.</summary>
    RolledForward,

    /// <summary>The hotel's business date is already today: nothing to do.</summary>
    UpToDate,
}

/// <summary>
/// The demo template's operational data (bookings, stays, folios, housekeeping, maintenance, night audits) for Aurora
/// Boutique Hotel, created through the real API on a virtual clock.
/// <list type="bullet">
/// <item>Fresh hotel (no business date stored yet): the business day starts 30 days ago and every day is played — bookings,
/// check-outs with payment, cleaning and inspection, room assignment and check-ins, OOO/OOS, night audit — then today's
/// morning up to the picture of the design brief (<see cref="DemoTemplatePlan"/>).</item>
/// <item>Seeded on an earlier day: the missing days are played with the same routine (new bookings from a deterministic
/// generator) and their night audits, so the hotel is at today's business date; nothing is deleted. Exact figures drift
/// from the design brief over the days — the exact picture is the demo sandboxes' job (task 2.9).</item>
/// <item>Business date already today: nothing.</item>
/// </list>
/// </summary>
public sealed partial class DemoTemplateSeeder(HotelOperations operations, ILogger<DemoTemplateSeeder> logger)
{
    /// <summary>Days before today whose stayover cleans are played.</summary>
    private const int StayoverDays = 3;

    private readonly Dictionary<int, CreatedReservation> _created = [];

    public async Task<DemoSeedOutcome> RunAsync(CancellationToken cancellationToken)
    {
        var clock = operations.Api.Clock;
        var today = AuroraTemplate.LocalDate(clock.RealUtcNow);
        var plan = DemoTemplatePlan.Create(today);
        try
        {
            // An unstored business day reads as the (virtual) local date: 30 days ago means "never used".
            clock.StartAt(AuroraTemplate.At(plan.HistoryStart, new TimeOnly(7, 0)));
            var businessDate = await operations.BusinessDateAsync(cancellationToken);
            if (businessDate == plan.HistoryStart)
            {
                await CreateAsync(plan, cancellationToken);
                await operations.SettleAsync(cancellationToken);
                return DemoSeedOutcome.Created;
            }

            if (businessDate >= today)
            {
                return DemoSeedOutcome.UpToDate;
            }

            clock.StartAt(AuroraTemplate.At(businessDate, new TimeOnly(7, 0)));
            for (var day = businessDate; day < today; day = day.AddDays(1))
            {
                await RoutineDayAsync(day, cancellationToken);
            }

            await operations.SettleAsync(cancellationToken);
            return DemoSeedOutcome.RolledForward;
        }
        finally
        {
            clock.ResetToRealTime();
        }
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Fresh hotel: the plan.
    // ---------------------------------------------------------------------------------------------------------------

    private async Task CreateAsync(DemoTemplatePlan plan, CancellationToken cancellationToken)
    {
        for (var day = plan.HistoryStart; day < plan.Today; day = day.AddDays(1))
        {
            LogDay(logger, day);
            await PlannedDayAsync(plan, day, cancellationToken);
        }

        LogDay(logger, plan.Today);
        await TodayAsync(plan, cancellationToken);
    }

    private async Task PlannedDayAsync(DemoTemplatePlan plan, DateOnly day, CancellationToken cancellationToken)
    {
        operations.At(day, new TimeOnly(7, 30));
        await CheckOutDueAsync(day, _ => true, cancellationToken);

        operations.At(day, new TimeOnly(9, 0));
        await BookAndCancelAsync(plan, day, cancellationToken);

        operations.At(day, new TimeOnly(10, 0));
        await operations.SettleAsync(cancellationToken);
        // Departure cleans every day (rooms must be ready for arrivals); stayovers only in the last days — older ones are
        // cancelled as superseded by the next night audit, as in a hotel that skipped them (keeps the seed fast).
        var stayovers = day >= plan.Today.AddDays(-StayoverDays);
        await operations.HousekeepingAsync(
            task =>
            {
                if (task.GetProperty("type").GetString() == "Stayover" && !stayovers)
                {
                    return CleaningTarget.Leave;
                }

                return DemoTemplatePlan.UninspectedDepartureDaysBeforeToday.Any(room => day >= plan.Today.AddDays(-room.Value) && RoomOf(task) == room.Key)
                    ? CleaningTarget.Completed
                    : CleaningTarget.Inspected;
            },
            cancellationToken);

        operations.At(day, new TimeOnly(13, 0));
        await AssignArrivalsAsync(plan, day, _ => true, cancellationToken);

        var time = new TimeOnly(14, 0);
        foreach (var arrival in plan.Reservations.Where(reservation => reservation.Arrival == day && reservation.CancelOn is null).OrderBy(reservation => reservation.Index))
        {
            if (_created.TryGetValue(arrival.Index, out var created))
            {
                operations.At(day, time);
                time = time.AddMinutes(9);
                await operations.ArriveAsync(created.Id, created.LineId, arrival.AssignOnArrivalDay, $"check-in/{arrival.Index}", cancellationToken);
            }
        }

        operations.At(day, new TimeOnly(21, 0));
        foreach (var period in plan.Periods.Where(period => period.StartOn == day))
        {
            await operations.StartPeriodAsync(period, $"period/{period.Room}/{day:yyyyMMdd}", cancellationToken);
        }

        operations.At(day, new TimeOnly(23, 30));
        await operations.NightAuditAsync($"night-audit/{day:yyyyMMdd}", cancellationToken);
    }

    /// <summary>Today until the picture of the design brief (times are compressed into the part of today already past).</summary>
    private async Task TodayAsync(DemoTemplatePlan plan, CancellationToken cancellationToken)
    {
        var today = plan.Today;
        var clock = operations.Api.Clock;
        var realNow = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.RealUtcNow, AuroraTemplate.TimeZone).DateTime);
        void At(int hour, int minute)
        {
            var designed = new TimeOnly(hour, minute);
            var start = new TimeOnly(7, 0);
            var end = new TimeOnly(14, 52);
            if (realNow < end.AddMinutes(1))
            {
                // Map 07:00–14:52 onto 00:01 … one minute before now, so nothing happens "in the future".
                var available = Math.Max(0, (realNow - new TimeOnly(0, 1)).TotalMinutes - 1);
                var share = (designed - start).TotalMinutes / (end - start).TotalMinutes;
                designed = new TimeOnly(0, 1).AddMinutes(Math.Clamp(share, 0, 1) * available);
            }

            operations.At(today, designed);
        }

        At(7, 30);
        await CheckOutDueAsync(today, room => DemoTemplatePlan.DepartedToday.Contains(room) && room != 308, cancellationToken);

        At(9, 0);
        await BookAndCancelAsync(plan, today, cancellationToken);

        At(9, 30);
        await AssignArrivalsAsync(plan, today, room => DemoTemplatePlan.AssignedArrivals.Contains(room), cancellationToken);

        At(10, 0);
        await operations.SettleAsync(cancellationToken);
        await operations.HousekeepingAsync(
            task =>
            {
                var room = RoomOf(task);
                return task.GetProperty("type").GetString() switch
                {
                    "Stayover" when DemoTemplatePlan.StayoversNotStarted.Contains(room) => CleaningTarget.Leave,
                    "Stayover" when DemoTemplatePlan.StayoversInProgress.Contains(room) => CleaningTarget.Started,
                    "Stayover" => CleaningTarget.Completed,
                    "Departure" when DemoTemplatePlan.DeparturesInProgress.Contains(room) => CleaningTarget.Started,
                    _ => CleaningTarget.Leave,
                };
            },
            cancellationToken);

        // Room 308: checked out at 14:10, cleaned, inspected at 14:48 (design brief).
        At(14, 10);
        await CheckOutDueAsync(today, room => room == 308, cancellationToken);
        At(14, 20);
        await operations.SettleAsync(cancellationToken);
        await operations.HousekeepingAsync(task => RoomOf(task) == 308 ? CleaningTarget.Started : CleaningTarget.Leave, cancellationToken);
        At(14, 40);
        await operations.HousekeepingAsync(task => RoomOf(task) == 308 ? CleaningTarget.Completed : CleaningTarget.Leave, cancellationToken);
        At(14, 48);
        await operations.HousekeepingAsync(task => RoomOf(task) == 308 ? CleaningTarget.Inspected : CleaningTarget.Leave, cancellationToken);
    }

    private async Task BookAndCancelAsync(DemoTemplatePlan plan, DateOnly day, CancellationToken cancellationToken)
    {
        foreach (var booking in plan.Reservations.Where(reservation => reservation.BookedOn == day).OrderBy(reservation => reservation.Index))
        {
            var created = await operations.BookAsync(booking, $"booking/{booking.Index}", cancellationToken);
            if (created is null)
            {
                continue;
            }

            _created[booking.Index] = created;
            if (booking.AssignAtBooking && booking.Room is { } room)
            {
                await SimulationApi.RequireAsync(operations.AssignRoomAsync(created.Id, created.LineId, AuroraTemplate.RoomId(room), cancellationToken), $"Assigning room {room}");
            }
        }

        foreach (var booking in plan.Reservations.Where(reservation => reservation.CancelOn == day))
        {
            if (_created.TryGetValue(booking.Index, out var created))
            {
                await operations.CancelAsync(created.Id, $"cancellation/{booking.Index}", cancellationToken);
            }
        }
    }

    private async Task AssignArrivalsAsync(DemoTemplatePlan plan, DateOnly day, Func<int, bool> rooms, CancellationToken cancellationToken)
    {
        foreach (var arrival in plan.Reservations.Where(reservation =>
                     reservation is { AssignOnArrivalDay: true, AssignAtBooking: false, Room: { } room, CancelOn: null } && reservation.Arrival == day && rooms(room)))
        {
            if (_created.TryGetValue(arrival.Index, out var created))
            {
                await SimulationApi.RequireAsync(
                    operations.AssignRoomAsync(created.Id, created.LineId, AuroraTemplate.RoomId(arrival.Room!.Value), cancellationToken),
                    $"Assigning room {arrival.Room} to {arrival.LastName}");
            }
        }
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Seeded on an earlier day: the routine.
    // ---------------------------------------------------------------------------------------------------------------

    private async Task RoutineDayAsync(DateOnly day, CancellationToken cancellationToken)
    {
        LogDay(logger, day);
        operations.At(day, new TimeOnly(7, 30));
        foreach (var stay in await operations.InHouseAsync(null, cancellationToken))
        {
            if (Date(stay, "expectedDeparture") <= day)
            {
                await operations.CheckOutAsync(stay.GetProperty("id").GetGuid(), $"check-out/{stay.GetProperty("id").GetGuid()}", cancellationToken);
            }
        }

        operations.At(day, new TimeOnly(9, 0));
        await GeneratedBookingsAsync(day, cancellationToken);

        operations.At(day, new TimeOnly(10, 0));
        await operations.SettleAsync(cancellationToken);
        await operations.HousekeepingAsync(_ => CleaningTarget.Inspected, cancellationToken);

        var time = new TimeOnly(14, 0);
        foreach (var reservation in await operations.ArrivalsAsync(day, cancellationToken))
        {
            var id = reservation.GetProperty("id").GetGuid();
            foreach (var line in reservation.GetProperty("lines").EnumerateArray())
            {
                operations.At(day, time);
                time = time.AddMinutes(9);
                var hasRoom = line.GetProperty("rooms").GetArrayLength() > 0;
                await operations.ArriveAsync(id, line.GetProperty("id").GetGuid(), hasRoom, $"check-in/{id}/{line.GetProperty("id").GetGuid()}", cancellationToken);
            }
        }

        operations.At(day, new TimeOnly(23, 30));
        await operations.NightAuditAsync($"night-audit/{day:yyyyMMdd}", cancellationToken);
    }

    /// <summary>A few new bookings a day for the next two weeks, in room types that still have rooms (deterministic per date).</summary>
    private async Task GeneratedBookingsAsync(DateOnly day, CancellationToken cancellationToken)
    {
        var random = new Random(day.DayNumber);
        var count = random.Next(2, 5);
        for (var number = 0; number < count; number++)
        {
            var arrival = day.AddDays(random.Next(1, 15));
            var departure = arrival.AddDays(random.Next(1, 5));
            var types = await operations.AvailableTypesAsync(arrival, departure, 3, cancellationToken);
            if (types.Count == 0)
            {
                continue;
            }

            var type = types[random.Next(types.Count)];
            var booking = new PlannedReservation(
                number, type, null, day, arrival, departure, _names[random.Next(_names.Length)].First, _names[random.Next(_names.Length)].Last,
                "en", 0, "Ota", AuroraTemplate.Bar, 1, 0, null, AssignAtBooking: false, AssignOnArrivalDay: false, CancelOn: null);
            await operations.BookAsync(booking, $"generated/{day:yyyyMMdd}/{number}", cancellationToken);
        }
    }

    private static readonly (string First, string Last)[] _names =
    [
        ("Sara", "Lindholm"), ("Jamal", "Rahimi"), ("Petra", "Horvat"), ("Liam", "O'Neill"), ("Defne", "Arslan"),
        ("Anton", "Volkov"), ("Lucia", "Ferrari"), ("Ben", "Hartmann"), ("Mira", "Celik"), ("Theo", "Laurent"),
    ];

    private async Task CheckOutDueAsync(DateOnly day, Func<int, bool> rooms, CancellationToken cancellationToken)
    {
        foreach (var stay in await operations.InHouseAsync(day, cancellationToken))
        {
            if (rooms(int.Parse(stay.GetProperty("roomNumber").GetString()!, CultureInfo.InvariantCulture)))
            {
                await operations.CheckOutAsync(stay.GetProperty("id").GetGuid(), $"check-out/{stay.GetProperty("id").GetGuid()}", cancellationToken);
            }
        }
    }

    private static int RoomOf(JsonElement task) => int.Parse(task.GetProperty("roomNumber").GetString()!, CultureInfo.InvariantCulture);

    private static DateOnly Date(JsonElement element, string property) => DateOnly.Parse(element.GetProperty(property).GetString()!, CultureInfo.InvariantCulture);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo template: playing {Day}")]
    private static partial void LogDay(ILogger logger, DateOnly day);
}
