using System.Globalization;
using HospitalityOS.IntegrationTests;
using HospitalityOS.Simulation.DemoTemplate;
using Microsoft.AspNetCore.Mvc.Testing;

namespace HospitalityOS.Simulation.Tests;

/// <summary>
/// The demo template seed against a real PostgreSQL: played through the real endpoints on a virtual clock, it produces
/// the picture of the design brief (design-tokens.md §6, Command Center), changes nothing when run again the same day and
/// rolls forward when run on a later day. Results are read through the regular API (real clock), as a user would.
/// </summary>
public sealed class DemoTemplateSeedTests(SimulationDatabase database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Seed_produces_the_design_brief_picture_is_idempotent_and_rolls_forward()
    {
        await database.LoadDevSeedAsync(Token);
        var realTime = new ShiftableTimeProvider();
        var clock = new VirtualClock(realTime);
        await using var api = new ApiFactory(database, configureServices: services => services.AddVirtualClock(clock));
        await api.StartAsync();
        using var http = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        var today = AuroraTemplate.LocalDate(realTime.GetUtcNow());

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var outcome = await SeedDemoMode.PlayAsync(api.Services, http, Token);
        TestContext.Current.TestOutputHelper?.WriteLine($"Demo template seeded in {watch.Elapsed.TotalSeconds:F1} s");

        Assert.Equal(DemoSeedOutcome.Created, outcome);
        using var reception = await database.SignInSeedUserAsync(DevSeed.ReceptionistEmail, DevSeed.BoutiqueHotel, Token);
        var board = await BoardAsync(reception);
        Assert.Equal(today, board.BusinessDate);
        var picture = Picture(board.Rooms);
        AssertDesignBriefPicture(picture);

        // Today's arrivals: 8, three of them still without a room; Amelia Foster in 208 due at 15:20.
        var arrivals = (await reception.GetJsonAsync($"/api/reservations?arrivalFrom={today:yyyy-MM-dd}&arrivalTo={today:yyyy-MM-dd}&status=Confirmed", Token)).Body.EnumerateArray().ToList();
        Assert.Equal(8, arrivals.Count);
        Assert.Equal(3, arrivals.Count(reservation => reservation.GetProperty("lines")[0].GetProperty("rooms").GetArrayLength() == 0));
        var amelia = Assert.Single(arrivals, reservation => reservation.GetProperty("booker").GetProperty("lastName").GetString() == "Foster");
        Assert.Equal("15:20:00", amelia.GetProperty("expectedArrivalTime").GetString());
        Assert.Equal("208", amelia.GetProperty("lines")[0].GetProperty("rooms")[0].GetProperty("roomNumber").GetString());

        // Tomorrow: Lucas Price was booked into 108 before it went out of order → conflict.
        var tomorrow = today.AddDays(1);
        var lucas = Assert.Single(
            (await reception.GetJsonAsync($"/api/reservations?arrivalFrom={tomorrow:yyyy-MM-dd}&arrivalTo={tomorrow:yyyy-MM-dd}", Token)).Body.EnumerateArray(),
            reservation => reservation.GetProperty("booker").GetProperty("lastName").GetString() == "Price");
        var segment = lucas.GetProperty("lines")[0].GetProperty("rooms")[0];
        Assert.Equal("108", segment.GetProperty("roomNumber").GetString());
        Assert.Equal("OutOfOrder", segment.GetProperty("blockedBy").GetString());
        Assert.Contains("Conflict", picture["108"].Flags);

        // About 120 reservations over ±30 days.
        var count = 0;
        foreach (var from in new[] { today.AddDays(-DemoTemplatePlan.HistoryDays), today.AddDays(1) })
        {
            var to = from == today.AddDays(1) ? today.AddDays(DemoTemplatePlan.HistoryDays) : today;
            count += (await reception.GetJsonAsync($"/api/reservations?arrivalFrom={from:yyyy-MM-dd}&arrivalTo={to:yyyy-MM-dd}", Token)).Body.GetArrayLength();
        }

        Assert.InRange(count, 100, 140);

        // Night audits ran: the guest in 204 (Daniel Moore, Deluxe, EUR 142) has room charges on the folio.
        var stay = Assert.Single((await reception.GetJsonAsync("/api/stays", Token)).Body.EnumerateArray(), candidate => candidate.GetProperty("roomNumber").GetString() == "204");
        var folio = (await reception.GetJsonAsync($"/api/folios?stayId={stay.GetProperty("id").GetGuid()}", Token)).Body;
        var charges = folio.GetProperty("entries").EnumerateArray().Where(entry => entry.GetProperty("category").GetString() == "Room").ToList();
        Assert.NotEmpty(charges);
        Assert.All(charges, charge => Assert.Equal(142m, decimal.Parse(charge.GetProperty("amount").GetProperty("amount").ToString(), CultureInfo.InvariantCulture)));

        // H6 over 30 days of history: no stayover of an earlier day is left open or assigned (those that were never
        // started expired); today's three started stayovers are in progress, their rooms Cleaning.
        Assert.Equal(0, await StayoversAsync("business_date < @d AND status IN ('Open', 'Assigned')", today));
        Assert.True(await StayoversAsync("business_date < @d AND status = 'Expired'", today) > 0);
        Assert.Equal(0, await StayoversAsync("business_date < @d AND status = 'Cancelled' AND stay_id IN (SELECT stay_id FROM housekeeping.in_house_stays)", today));
        Assert.Equal(["103", "207", "301"], await StayoverRoomsAsync("business_date = @d AND status = 'InProgress'", today));
        Assert.Equal(["102", "204", "206"], await StayoverRoomsAsync("business_date = @d AND status = 'Open'", today));

        // Same day again: nothing changes.
        Assert.Equal(DemoSeedOutcome.UpToDate, await SeedDemoMode.PlayAsync(api.Services, http, Token));
        var again = await BoardAsync(reception);
        Assert.Equal(board.Sequence, again.Sequence);

        // A day later: the missing day is played and audited; the hotel is at the new business date.
        realTime.Shift(TimeSpan.FromDays(1));
        Assert.Equal(DemoSeedOutcome.RolledForward, await SeedDemoMode.PlayAsync(api.Services, http, Token));
        var business = (await reception.GetJsonAsync("/api/business-day", Token)).Body;
        Assert.Equal(tomorrow, DateOnly.Parse(business.GetProperty("date").GetString()!, CultureInfo.InvariantCulture));
        Assert.Empty((await reception.GetJsonAsync($"/api/stays?departure={today:yyyy-MM-dd}", Token)).Body.EnumerateArray());

        // H6 after the played day: no stayover of an earlier day is left open or assigned.
        Assert.Equal(0, await StayoversAsync("business_date < @d AND status IN ('Open', 'Assigned')", tomorrow));
    }

    private const string Stayovers = "FROM housekeeping.cleaning_tasks t WHERE t.type = 'Stayover' AND t.property_id = @p AND ";

    private Task<long> StayoversAsync(string condition, DateOnly date) =>
        SqlHelpers.ScalarAsync<long>(database.SuperuserConnectionString, $"SELECT count(*) {Stayovers}{condition}", Token, ("p", DevSeed.BoutiqueHotel.Value), ("d", date));

    /// <summary>Room numbers of the matching stayovers, sorted.</summary>
    private async Task<string[]> StayoverRoomsAsync(string condition, DateOnly date)
    {
        var rooms = await SqlHelpers.ScalarAsync<string?>(
            database.SuperuserConnectionString,
            $"SELECT string_agg(r.number, ',' ORDER BY r.number) FROM property.rooms r WHERE r.id IN (SELECT t.room_id {Stayovers}{condition})",
            Token,
            ("p", DevSeed.BoutiqueHotel.Value),
            ("d", date));
        return rooms is null ? [] : rooms.Split(',');
    }

    /// <summary>design-tokens.md §6: 30 occupied / 12 vacant; Dirty 6, Cleaning 4, Clean 20, Inspected 12; 108 and 312
    /// out of order, 213 out of service; 6 departures, 5 assigned arrivals; 204, 207, 208 as described.</summary>
    private static void AssertDesignBriefPicture(IReadOnlyDictionary<string, BoardRoom> rooms)
    {
        Assert.Equal(42, rooms.Count);
        Assert.Equal(30, rooms.Values.Count(room => room.Occupancy == "Occupied"));
        Assert.Equal(12, rooms.Values.Count(room => room.Occupancy == "Vacant"));
        string[] Rooms(string state) => [.. rooms.Values.Where(room => room.Cleanliness == state).Select(room => room.Number).Order(StringComparer.Ordinal)];
        Assert.Equal(["101", "102", "204", "206", "208", "210"], Rooms("Dirty"));
        Assert.Equal(["103", "112", "207", "301"], Rooms("Cleaning"));
        Assert.Equal(["105", "109", "110", "113", "202", "211", "303", "305", "308", "309", "312", "314"], Rooms("Inspected"));
        Assert.Equal(20, Rooms("Clean").Length);
        Assert.Equal(["108", "312"], rooms.Values.Where(room => room.Operational == "OutOfOrder").Select(room => room.Number).Order(StringComparer.Ordinal));
        Assert.Equal(["213"], rooms.Values.Where(room => room.Operational == "OutOfService").Select(room => room.Number));
        Assert.Equal(6, rooms.Values.Count(room => room.DepartureToday));
        Assert.Equal(["113", "208", "305", "308", "314"], rooms.Values.Where(room => room.ArrivalToday).Select(room => room.Number).Order(StringComparer.Ordinal));

        Assert.Equal(("Occupied", "Dirty"), (rooms["204"].Occupancy, rooms["204"].Cleanliness));
        Assert.Equal("Occupied", rooms["207"].Occupancy);
        Assert.Equal(("Vacant", "Dirty", true), (rooms["208"].Occupancy, rooms["208"].Cleanliness, rooms["208"].ArrivalToday));
        Assert.Equal(("Vacant", "Inspected"), (rooms["308"].Occupancy, rooms["308"].Cleanliness));
    }

    private sealed record BoardRoom(string Number, string Occupancy, string? Cleanliness, string Operational, bool ArrivalToday, bool DepartureToday, IReadOnlyList<string> Flags);

    private sealed record Board(DateOnly BusinessDate, long Sequence, IReadOnlyList<BoardRoom> Rooms);

    private static async Task<Board> BoardAsync(HttpClient client)
    {
        var body = (await client.GetJsonAsync("/api/insights/room-board", Token)).Body;
        return new Board(
            DateOnly.Parse(body.GetProperty("businessDate").GetString()!, CultureInfo.InvariantCulture),
            body.GetProperty("sequence").GetInt64(),
            [
                .. body.GetProperty("rooms").EnumerateArray().Select(room => new BoardRoom(
                    room.GetProperty("number").GetString()!,
                    room.GetProperty("occupancy").GetString()!,
                    room.GetProperty("cleanliness").GetString(),
                    room.GetProperty("operational").GetString()!,
                    room.GetProperty("arrivalToday").GetBoolean(),
                    room.GetProperty("departureToday").GetBoolean(),
                    [.. room.GetProperty("flags").EnumerateArray().Select(flag => flag.GetString()!)])),
            ]);
    }

    private static Dictionary<string, BoardRoom> Picture(IEnumerable<BoardRoom> rooms) => rooms.ToDictionary(room => room.Number);

    /// <summary>Real time that the test can move forward ("the developer starts the stack a day later").</summary>
    private sealed class ShiftableTimeProvider : TimeProvider
    {
        private TimeSpan _shift;

        public void Shift(TimeSpan by) => _shift += by;

        public override DateTimeOffset GetUtcNow() => System.GetUtcNow() + _shift;
    }
}
