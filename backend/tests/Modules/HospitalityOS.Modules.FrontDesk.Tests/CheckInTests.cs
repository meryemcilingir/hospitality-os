using System.Net;
using HospitalityOS.IntegrationTests;
using HospitalityOS.Modules.FrontDesk.Features.Common;

namespace HospitalityOS.Modules.FrontDesk.Tests;

/// <summary>Task 1.8: check-in (F1, F2, M4) as an atomic stay operation (ADR-0016).</summary>
public sealed class CheckInTests(PostgresFixture database, FakeReadinessApi fake) : IClassFixture<FakeReadinessApi>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task F2_check_in_creates_the_stay_occupies_the_room_and_puts_the_reservation_in_house()
    {
        var hotel = await database.StayHotelAsync(Token);
        var room = hotel.Hotel.Type("DBL").RoomIds[0];
        var booking = await hotel.ArrivalAsync(room, cancellationToken: Token);

        var checkedIn = await hotel.CheckInAsync(booking, cancellationToken: Token);
        var reservation = await hotel.ReservationAsync(booking.ReservationId, Token);
        var business = await hotel.Desk.GetJsonAsync("/api/business-day", Token);

        Assert.Equal(HttpStatusCode.Created, checkedIn.Status);
        Assert.Equal("InHouse", checkedIn.Body.GetProperty("status").GetString());
        Assert.Equal(room, checkedIn.Body.GetProperty("roomId").GetGuid());
        Assert.Equal(Iso(hotel.Today.AddDays(2)), checkedIn.Body.GetProperty("expectedDeparture").GetString());
        Assert.Equal("InHouse", reservation.GetProperty("status").GetString());
        Assert.Equal(Iso(hotel.Today), business.Body.GetProperty("date").GetString());
        Assert.Equal(hotel.Hotel.TimeZoneId, business.Body.GetProperty("timeZoneId").GetString());
        Assert.Equal("Occupied", await SqlHelpers.ScalarAsync<string>(database.SuperuserConnectionString, "SELECT state FROM frontdesk.room_occupancy WHERE room_id = @r", Token, ("r", room)));
        var events = await database.EventsAsync("frontdesk", "frontdesk.stay-checked-in", hotel.Hotel.Tenant.TenantId, Token);
        Assert.True(Assert.Single(events).GetProperty("vip").GetBoolean());
        Assert.Single(await database.EventsAsync("frontdesk", "frontdesk.room-occupancy-changed", hotel.Hotel.Tenant.TenantId, Token));
    }

    [Fact]
    public async Task F1_a_line_is_checked_in_once_and_only_on_its_arrival_day_with_a_room()
    {
        var hotel = await database.StayHotelAsync(Token);
        var rooms = hotel.Hotel.Type("DBL").RoomIds;
        var arrival = await hotel.ArrivalAsync(rooms[0], cancellationToken: Token);
        await hotel.CheckInAsync(arrival, cancellationToken: Token);
        var tomorrow = await hotel.BookAsync(hotel.Today.AddDays(1), 1, cancellationToken: Token);
        await hotel.AssignAsync(tomorrow, rooms[1], Token);
        var noRoom = await hotel.BookAsync(hotel.Today, 1, cancellationToken: Token);

        var twice = await hotel.CheckInAsync(arrival, cancellationToken: Token);
        var early = await hotel.CheckInAsync(tomorrow, cancellationToken: Token);
        var unassigned = await hotel.CheckInAsync(noRoom, cancellationToken: Token);

        Assert.Equal("frontdesk.already_checked_in", twice.Code);
        Assert.Equal("reservations.arrival_not_today", early.Code);
        Assert.Equal("reservations.no_room_assigned", unassigned.Code);
    }

    [Fact]
    public async Task F1_a_cancelled_reservation_cannot_be_checked_in()
    {
        var hotel = await database.StayHotelAsync(Token);
        var booking = await hotel.ArrivalAsync(hotel.Hotel.Type("DBL").RoomIds[0], cancellationToken: Token);
        await hotel.Desk.PostJsonAsync($"/api/reservations/{booking.ReservationId}/cancellation", new { }, Token);

        var response = await hotel.CheckInAsync(booking, cancellationToken: Token);

        Assert.Equal("reservations.not_confirmed", response.Code);
    }

    [Fact]
    public async Task ADR0016_check_in_failing_in_FrontDesk_rolls_back_the_reservation_status()
    {
        var hotel = await database.StayHotelAsync(Token);
        var booking = await hotel.ArrivalAsync(hotel.Hotel.Type("DBL").RoomIds[0], cancellationToken: Token);

        await using (await FaultInjection.FailOnAsync(database, "frontdesk.stays", "INSERT", hotel.Hotel.Tenant.TenantId, Token))
        {
            var failed = await hotel.CheckInAsync(booking, cancellationToken: Token);
            Assert.Equal(HttpStatusCode.InternalServerError, failed.Status);
        }

        Assert.Equal("Confirmed", (await hotel.ReservationAsync(booking.ReservationId, Token)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Created, (await hotel.CheckInAsync(booking, cancellationToken: Token)).Status);
    }

    [Fact]
    public async Task ADR0016_check_in_failing_in_Reservations_leaves_no_stay_and_no_occupied_room()
    {
        var hotel = await database.StayHotelAsync(Token);
        var room = hotel.Hotel.Type("DBL").RoomIds[0];
        var booking = await hotel.ArrivalAsync(room, cancellationToken: Token);

        await using (await FaultInjection.FailOnAsync(database, "reservations.reservations", "UPDATE", hotel.Hotel.Tenant.TenantId, Token))
        {
            var failed = await hotel.CheckInAsync(booking, cancellationToken: Token);
            Assert.Equal(HttpStatusCode.InternalServerError, failed.Status);
        }

        Assert.Equal(0L, await SqlHelpers.ScalarAsync<long>(database.SuperuserConnectionString, "SELECT count(*) FROM frontdesk.stays WHERE line_id = @l", Token, ("l", booking.LineId)));
        Assert.Equal(0L, await SqlHelpers.ScalarAsync<long>(database.SuperuserConnectionString, "SELECT count(*) FROM frontdesk.room_occupancy WHERE room_id = @r AND state = 'Occupied'", Token, ("r", room)));
        Assert.Empty(await database.EventsAsync("frontdesk", "frontdesk.stay-checked-in", hotel.Hotel.Tenant.TenantId, Token));
    }

    [Theory]
    [InlineData(nameof(OperationalState.OutOfOrder))]
    [InlineData(nameof(OperationalState.OutOfService))]
    public async Task M4_a_room_out_of_order_or_service_cannot_be_checked_into(string operational)
    {
        var state = Enum.Parse<OperationalState>(operational);
        var hotel = await database.StayHotelAsync(Token, fake.Api);
        var room = hotel.Hotel.Type("DBL").RoomIds[0];
        var booking = await hotel.ArrivalAsync(room, cancellationToken: Token);
        FakeRoomReadiness.Set(room, state, CleanlinessState.Clean);

        var refused = await hotel.CheckInAsync(booking, overrideReason: "Guest insists", cancellationToken: Token);

        Assert.Equal("frontdesk.room_out_of_service", refused.Code);
        Assert.Equal("Confirmed", (await hotel.ReservationAsync(booking.ReservationId, Token)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task F1_a_dirty_room_needs_a_reason_and_the_override_is_audited()
    {
        var hotel = await database.StayHotelAsync(Token, fake.Api);
        var room = hotel.Hotel.Type("DBL").RoomIds[0];
        var booking = await hotel.ArrivalAsync(room, cancellationToken: Token);
        FakeRoomReadiness.Set(room, OperationalState.InService, CleanlinessState.Dirty);

        var warned = await hotel.CheckInAsync(booking, cancellationToken: Token);
        var confirmed = await hotel.CheckInAsync(booking, overrideReason: "Guest accepts; HK cleans while luggage is stored", cancellationToken: Token);

        Assert.Equal("frontdesk.room_not_ready", warned.Code);
        Assert.Equal(HttpStatusCode.Created, confirmed.Status);
        var audited = await SqlHelpers.ScalarAsync<string>(
            database.SuperuserConnectionString,
            "SELECT after::text FROM audit.audit_logs WHERE tenant_id = @t AND entity_type = 'frontdesk.check_in_overrides' AND action = 'Created'",
            Token,
            ("t", hotel.Hotel.Tenant.TenantId.Value));
        Assert.Contains("Dirty", audited, StringComparison.Ordinal);
        Assert.Contains("Guest accepts", audited, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Housekeeping_supervisor_may_not_check_in()
    {
        var hotel = await database.StayHotelAsync(Token);
        var booking = await hotel.ArrivalAsync(hotel.Hotel.Type("DBL").RoomIds[0], cancellationToken: Token);
        using var supervisor = await database.SignInAsync(hotel.Hotel.Tenant, "HKS", Token);

        var response = await supervisor.PostJsonAsync("/api/stays", new { reservationId = booking.ReservationId, lineId = booking.LineId }, Token, Guid.NewGuid().ToString("N"));

        Assert.Equal(HttpStatusCode.Forbidden, response.Status);
    }

    private static string Iso(DateOnly date) => date.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
}
