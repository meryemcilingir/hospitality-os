using System.Net;
using System.Text.Json;
using HospitalityOS.IntegrationTests;
using HospitalityOS.Modules.FrontDesk.Features.Common;

namespace HospitalityOS.Modules.FrontDesk.Tests;

/// <summary>Task 1.9: walk-in (F3), extension (F4) and room move (F5) — each atomic across modules (ADR-0016).</summary>
public sealed class StayOperationTests(PostgresFixture database, FakeReadinessApi fake) : IClassFixture<FakeReadinessApi>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // ---------- Walk-in (F3) ----------

    [Fact]
    public async Task F3_walk_in_books_assigns_and_checks_in_in_one_command()
    {
        var hotel = await database.StayHotelAsync(Token);
        var room = hotel.Hotel.Type("DBL").RoomIds[0];

        var walkIn = await WalkInAsync(hotel, room, nights: 2);

        Assert.Equal(HttpStatusCode.Created, walkIn.Status);
        Assert.True(walkIn.Body.GetProperty("isWalkIn").GetBoolean());
        var reservation = await hotel.ReservationAsync(walkIn.Body.GetProperty("reservationId").GetGuid(), Token);
        Assert.Equal("InHouse", reservation.GetProperty("status").GetString());
        Assert.Equal("WalkIn", reservation.GetProperty("source").GetString());
        Assert.Equal(room, reservation.GetProperty("lines")[0].GetProperty("rooms")[0].GetProperty("roomId").GetGuid());
        Assert.Equal("1,1", await SoldAsync(hotel, "DBL", hotel.Today, hotel.Today.AddDays(1)));
    }

    [Fact]
    public async Task F3_walk_in_obeys_R1_and_R6()
    {
        var hotel = await database.StayHotelAsync(Token, roomTypes: [("DBL", 2, 3)]);
        var rooms = hotel.Hotel.Type("DBL").RoomIds;
        await hotel.ArrivalAsync(rooms[0], cancellationToken: Token); // room 0 assigned for tonight (1 of 3 sold)

        var roomTaken = await WalkInAsync(hotel, rooms[0], nights: 1);   // R6: inventory is left, the room is not
        await hotel.BookAsync(hotel.Today, 1, cancellationToken: Token);
        await hotel.BookAsync(hotel.Today, 1, cancellationToken: Token); // 3 of 3 sold
        var soldOut = await WalkInAsync(hotel, rooms[1], nights: 1);     // R1: the room is free, the type is sold out

        Assert.Equal("reservations.room_already_assigned", roomTaken.Code);
        Assert.Equal("reservations.no_availability", soldOut.Code);
        Assert.Equal("3", await SoldAsync(hotel, "DBL", hotel.Today));
    }

    [Fact]
    public async Task F3_M4_walk_in_into_a_room_out_of_order_is_refused()
    {
        var hotel = await database.StayHotelAsync(Token, fake.Api);
        var room = hotel.Hotel.Type("DBL").RoomIds[0];
        FakeRoomReadiness.Set(room, OperationalState.OutOfOrder, CleanlinessState.Clean);

        var refused = await WalkInAsync(hotel, room, nights: 1);

        Assert.Equal("frontdesk.room_out_of_service", refused.Code);
        Assert.Equal("0", await SoldAsync(hotel, "DBL", hotel.Today));
    }

    [Fact]
    public async Task ADR0016_walk_in_failing_in_FrontDesk_leaves_no_reservation_no_inventory_and_no_assignment()
    {
        var hotel = await database.StayHotelAsync(Token);
        await using (await FaultInjection.FailOnAsync(database, "frontdesk.stays", "INSERT", hotel.Hotel.Tenant.TenantId, Token))
        {
            Assert.Equal(HttpStatusCode.InternalServerError, (await WalkInAsync(hotel, hotel.Hotel.Type("DBL").RoomIds[0], nights: 1)).Status);
        }

        Assert.Equal(0L, await CountAsync(hotel, "reservations.reservations"));
        Assert.Equal(0L, await CountAsync(hotel, "reservations.room_assignments"));
        Assert.Equal("0", await SoldAsync(hotel, "DBL", hotel.Today));
    }

    [Fact]
    public async Task ADR0016_walk_in_failing_in_Reservations_leaves_no_stay_and_no_inventory()
    {
        var hotel = await database.StayHotelAsync(Token);
        await using (await FaultInjection.FailOnAsync(database, "reservations.room_assignments", "INSERT", hotel.Hotel.Tenant.TenantId, Token))
        {
            Assert.Equal(HttpStatusCode.InternalServerError, (await WalkInAsync(hotel, hotel.Hotel.Type("DBL").RoomIds[0], nights: 1)).Status);
        }

        Assert.Equal(0L, await CountAsync(hotel, "frontdesk.stays"));
        Assert.Equal(0L, await CountAsync(hotel, "reservations.reservations"));
        Assert.Equal("0", await SoldAsync(hotel, "DBL", hotel.Today));
    }

    // ---------- Extension (F4) ----------

    [Fact]
    public async Task F4_extension_consumes_the_added_night_extends_the_room_and_prices_the_night()
    {
        var hotel = await database.StayHotelAsync(Token);
        var stay = await InHouseAsync(hotel, hotel.Hotel.Type("DBL").RoomIds[0], nights: 2);

        var extended = await ExtendAsync(hotel, stay, hotel.Today.AddDays(3));
        var reservation = await hotel.ReservationAsync(stay.GetProperty("reservationId").GetGuid(), Token);

        Assert.True(extended.Body.GetProperty("extended").GetBoolean());
        Assert.Equal(Iso(hotel.Today.AddDays(3)), extended.Body.GetProperty("stay").GetProperty("expectedDeparture").GetString());
        Assert.Equal(Iso(hotel.Today.AddDays(3)), reservation.GetProperty("departure").GetString());
        Assert.Equal(Iso(hotel.Today.AddDays(3)), reservation.GetProperty("lines")[0].GetProperty("rooms")[0].GetProperty("to").GetString());
        Assert.Equal("300.0000", reservation.GetProperty("total").GetProperty("amount").GetString());
        Assert.Equal("1,1,1", await SoldAsync(hotel, "DBL", hotel.Today, hotel.Today.AddDays(1), hotel.Today.AddDays(2)));
        Assert.Single(await database.EventsAsync("frontdesk", "frontdesk.stay-extended", hotel.Hotel.Tenant.TenantId, Token));
    }

    [Fact]
    public async Task F4_when_the_room_is_taken_the_extension_proposes_a_move_and_changes_nothing()
    {
        var hotel = await database.StayHotelAsync(Token);
        var rooms = hotel.Hotel.Type("DBL").RoomIds;
        var stay = await InHouseAsync(hotel, rooms[0], nights: 1);
        var next = await hotel.BookAsync(hotel.Today.AddDays(1), 1, cancellationToken: Token);
        await hotel.AssignAsync(next, rooms[0], Token);

        var response = await ExtendAsync(hotel, stay, hotel.Today.AddDays(2));

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.False(response.Body.GetProperty("extended").GetBoolean());
        Assert.Equal([rooms[1], rooms[2]], response.Body.GetProperty("proposedRooms").EnumerateArray().Select(room => room.GetProperty("roomId").GetGuid()));
        Assert.Equal(Iso(hotel.Today.AddDays(1)), response.Body.GetProperty("stay").GetProperty("expectedDeparture").GetString());
        Assert.Equal("1", await SoldAsync(hotel, "DBL", hotel.Today.AddDays(1)));
    }

    [Fact]
    public async Task F4_R1_extension_without_inventory_is_refused()
    {
        var hotel = await database.StayHotelAsync(Token);
        var stay = await InHouseAsync(hotel, hotel.Hotel.Type("DBL").RoomIds[0], nights: 1);
        await database.SetSoldAsync(hotel.Type("DBL"), hotel.Today.AddDays(1), 3, Token);

        var response = await ExtendAsync(hotel, stay, hotel.Today.AddDays(2));

        Assert.Equal("reservations.no_availability", response.Code);
    }

    [Fact]
    public async Task ADR0016_extension_failing_in_FrontDesk_rolls_back_inventory_reservation_and_room()
    {
        var hotel = await database.StayHotelAsync(Token);
        var stay = await InHouseAsync(hotel, hotel.Hotel.Type("DBL").RoomIds[0], nights: 1);
        await using (await FaultInjection.FailOnAsync(database, "frontdesk.stays", "UPDATE", hotel.Hotel.Tenant.TenantId, Token))
        {
            Assert.Equal(HttpStatusCode.InternalServerError, (await ExtendAsync(hotel, stay, hotel.Today.AddDays(2))).Status);
        }

        var reservation = await hotel.ReservationAsync(stay.GetProperty("reservationId").GetGuid(), Token);
        Assert.Equal(Iso(hotel.Today.AddDays(1)), reservation.GetProperty("departure").GetString());
        Assert.Equal(Iso(hotel.Today.AddDays(1)), reservation.GetProperty("lines")[0].GetProperty("rooms")[0].GetProperty("to").GetString());
        Assert.Equal("0", await SoldAsync(hotel, "DBL", hotel.Today.AddDays(1)));
    }

    [Fact]
    public async Task ADR0016_extension_failing_in_Reservations_leaves_the_stay_unchanged()
    {
        var hotel = await database.StayHotelAsync(Token);
        var stay = await InHouseAsync(hotel, hotel.Hotel.Type("DBL").RoomIds[0], nights: 1);
        await using (await FaultInjection.FailOnAsync(database, "reservations.room_assignments", "UPDATE", hotel.Hotel.Tenant.TenantId, Token))
        {
            Assert.Equal(HttpStatusCode.InternalServerError, (await ExtendAsync(hotel, stay, hotel.Today.AddDays(2))).Status);
        }

        var read = await hotel.Desk.GetJsonAsync($"/api/stays/{Id(stay)}", Token);
        Assert.Equal(Iso(hotel.Today.AddDays(1)), read.Body.GetProperty("expectedDeparture").GetString());
        Assert.Equal("0", await SoldAsync(hotel, "DBL", hotel.Today.AddDays(1)));
    }

    // ---------- Room move (F5) ----------

    [Fact]
    public async Task F5_room_move_ends_the_old_segment_starts_a_new_one_and_swaps_occupancy()
    {
        var hotel = await database.StayHotelAsync(Token);
        var rooms = hotel.Hotel.Type("DBL").RoomIds;
        var stay = await InHouseAsync(hotel, rooms[0], nights: 2);

        var moved = await MoveAsync(hotel, stay, rooms[1]);
        var reservation = await hotel.ReservationAsync(stay.GetProperty("reservationId").GetGuid(), Token);

        Assert.Equal(HttpStatusCode.OK, moved.Status);
        Assert.Equal(rooms[1], moved.Body.GetProperty("roomId").GetGuid());
        var segment = Assert.Single(reservation.GetProperty("lines")[0].GetProperty("rooms").EnumerateArray());
        Assert.Equal(rooms[1], segment.GetProperty("roomId").GetGuid());
        Assert.Equal(Iso(hotel.Today), segment.GetProperty("from").GetString());
        Assert.Equal("Vacant", await OccupancyAsync(rooms[0]));
        Assert.Equal("Occupied", await OccupancyAsync(rooms[1]));
        var moveEvent = Assert.Single(await database.EventsAsync("frontdesk", "frontdesk.stay-room-moved", hotel.Hotel.Tenant.TenantId, Token));
        Assert.Equal(rooms[0], moveEvent.GetProperty("fromRoomId").GetGuid());
    }

    [Fact]
    public async Task F5_R6_R7_moving_into_a_taken_room_or_another_type_needs_its_rules()
    {
        var hotel = await database.StayHotelAsync(Token);
        var dbl = hotel.Hotel.Type("DBL").RoomIds;
        var stay = await InHouseAsync(hotel, dbl[0], nights: 2);
        var other = await hotel.BookAsync(hotel.Today.AddDays(1), 1, cancellationToken: Token);
        await hotel.AssignAsync(other, dbl[1], Token);

        var taken = await MoveAsync(hotel, stay, dbl[1]);
        var otherType = await MoveAsync(hotel, stay, hotel.Hotel.Type("STE").RoomIds[0]);
        var upgrade = await MoveAsync(hotel, stay, hotel.Hotel.Type("STE").RoomIds[0], allowTypeChange: true);

        Assert.Equal("reservations.room_already_assigned", taken.Code);
        Assert.Equal("reservations.room_type_mismatch", otherType.Code);
        Assert.Equal(HttpStatusCode.OK, upgrade.Status);
        Assert.Equal("1", await SoldAsync(hotel, "DBL", hotel.Today)); // inventory stays on the booked type (R7)
    }

    [Fact]
    public async Task ADR0016_room_move_failing_in_FrontDesk_keeps_the_old_assignment()
    {
        var hotel = await database.StayHotelAsync(Token);
        var rooms = hotel.Hotel.Type("DBL").RoomIds;
        var stay = await InHouseAsync(hotel, rooms[0], nights: 2);
        await using (await FaultInjection.FailOnAsync(database, "frontdesk.stays", "UPDATE", hotel.Hotel.Tenant.TenantId, Token))
        {
            Assert.Equal(HttpStatusCode.InternalServerError, (await MoveAsync(hotel, stay, rooms[1])).Status);
        }

        var reservation = await hotel.ReservationAsync(stay.GetProperty("reservationId").GetGuid(), Token);
        var segment = Assert.Single(reservation.GetProperty("lines")[0].GetProperty("rooms").EnumerateArray());
        Assert.Equal(rooms[0], segment.GetProperty("roomId").GetGuid());
        Assert.Equal("Occupied", await OccupancyAsync(rooms[0]));
    }

    [Fact]
    public async Task ADR0016_room_move_failing_in_Reservations_keeps_the_stay_and_occupancy()
    {
        var hotel = await database.StayHotelAsync(Token);
        var rooms = hotel.Hotel.Type("DBL").RoomIds;
        var stay = await InHouseAsync(hotel, rooms[0], nights: 2);
        await using (await FaultInjection.FailOnAsync(database, "reservations.room_assignments", "INSERT", hotel.Hotel.Tenant.TenantId, Token))
        {
            Assert.Equal(HttpStatusCode.InternalServerError, (await MoveAsync(hotel, stay, rooms[1])).Status);
        }

        var read = await hotel.Desk.GetJsonAsync($"/api/stays/{Id(stay)}", Token);
        Assert.Equal(rooms[0], read.Body.GetProperty("roomId").GetGuid());
        Assert.Equal("Occupied", await OccupancyAsync(rooms[0]));
        Assert.Null(await OccupancyAsync(rooms[1]));
    }

    private static Guid Id(JsonElement stay) => stay.GetProperty("id").GetGuid();

    private static string Iso(DateOnly date) => date.ToString("O", System.Globalization.CultureInfo.InvariantCulture);

    private static Task<ApiResponse> WalkInAsync(StayHotel hotel, Guid room, int nights) =>
        hotel.Desk.PostJsonAsync(
            "/api/stays/walk-in",
            new
            {
                roomId = room,
                departure = hotel.Today.AddDays(nights),
                ratePlanId = hotel.Rates.BasePlanId,
                adults = 2,
                children = 0,
                booker = new { firstName = "Alan", lastName = "Turing", language = "en", vipLevel = 0 },
            },
            Token,
            Guid.NewGuid().ToString("N"));

    private static async Task<JsonElement> InHouseAsync(StayHotel hotel, Guid room, int nights)
    {
        var booking = await hotel.ArrivalAsync(room, nights, cancellationToken: Token);
        var stay = await hotel.CheckInAsync(booking, cancellationToken: Token);
        Assert.True(stay.Status == HttpStatusCode.Created, stay.ToString());
        return stay.Body;
    }

    private static Task<ApiResponse> ExtendAsync(StayHotel hotel, JsonElement stay, DateOnly departure) =>
        hotel.Desk.PostJsonAsync($"/api/stays/{Id(stay)}/extension", new { departure }, Token);

    private static Task<ApiResponse> MoveAsync(StayHotel hotel, JsonElement stay, Guid room, bool allowTypeChange = false) =>
        hotel.Desk.PostJsonAsync($"/api/stays/{Id(stay)}/room-move", new { roomId = room, reason = "Noise", allowTypeChange }, Token);

    private async Task<string> SoldAsync(StayHotel hotel, string type, params DateOnly[] nights)
    {
        var sold = new List<int>();
        foreach (var night in nights)
        {
            sold.Add(await SqlHelpers.ScalarAsync<int>(
                database.SuperuserConnectionString,
                "SELECT sold FROM reservations.room_type_inventory WHERE room_type_id = @type AND date = @date",
                Token,
                ("type", hotel.Type(type)),
                ("date", night)));
        }

        return string.Join(',', sold);
    }

    private Task<long> CountAsync(StayHotel hotel, string table) =>
        SqlHelpers.ScalarAsync<long>(database.SuperuserConnectionString, $"SELECT count(*) FROM {table} WHERE tenant_id = @t", Token, ("t", hotel.Hotel.Tenant.TenantId.Value));

    private Task<string?> OccupancyAsync(Guid room) =>
        SqlHelpers.ScalarAsync<string?>(database.SuperuserConnectionString, "SELECT state FROM frontdesk.room_occupancy WHERE room_id = @r", Token, ("r", room));
}
