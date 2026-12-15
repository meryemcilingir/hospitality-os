using System.Net;
using System.Text.Json;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.Housekeeping.Tests;

/// <summary>
/// Task 2.2: what the housekeeping screens rely on — the server checks every assignee against Identity (owner,
/// 2026-12-15: never trust a client's id), the assignee list for supervisors, and the arrival priority with the ETA.
/// </summary>
public sealed class HousekeepingUiSupportTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task H3_only_housekeeping_staff_of_this_property_can_be_assigned_others_get_422()
    {
        var hotel = await database.StayHotelAsync(Token);
        var tenant = hotel.Hotel.Tenant;
        var room = hotel.Hotel.Type("DBL").RoomIds[0];
        await CheckedOutAsync(hotel, room);
        using var supervisor = await database.SignInAsync(tenant, "HKS", Token);
        var task = await DepartureTaskIdAsync(supervisor, room);

        var housekeeper = await database.CreateStaffAsync(tenant, "HK", Token);
        var receptionist = await database.CreateStaffAsync(tenant, "REC", Token);
        var otherTenant = await database.CreateTenantAsync(Token);
        var otherTenantHousekeeper = await database.CreateStaffAsync(otherTenant, "HK", Token);
        var secondProperty = await database.CreatePropertyAsync(tenant.TenantId, Token);
        var otherPropertyHousekeeper = await database.CreateUserAsync(Token);
        await database.AddMembershipAsync(otherPropertyHousekeeper, tenant.TenantId, Token);
        await database.AssignRoleAsync(otherPropertyHousekeeper, tenant.TenantId, "HK", secondProperty, Token);

        var toReceptionist = await AssignAsync(supervisor, task, receptionist.UserId);
        var toOtherTenant = await AssignAsync(supervisor, task, otherTenantHousekeeper.UserId);
        var toOtherProperty = await AssignAsync(supervisor, task, otherPropertyHousekeeper.UserId);
        var toUnknown = await AssignAsync(supervisor, task, Guid.NewGuid());
        var afterRefusals = await DepartureTaskAsync(supervisor, room);
        var toHousekeeper = await AssignAsync(supervisor, task, housekeeper.UserId);
        var assignees = await supervisor.GetJsonAsync("/api/housekeeping/tasks/assignees", Token);
        using var housekeeperClient = await database.SignInAsync(tenant, "HK", Token);
        var housekeeperListsAssignees = await housekeeperClient.GetJsonAsync("/api/housekeeping/tasks/assignees", Token);

        foreach (var refused in new[] { toReceptionist, toOtherTenant, toOtherProperty, toUnknown })
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
            Assert.Equal("housekeeping.assignee_not_eligible", refused.Code);
        }

        Assert.Equal(JsonValueKind.Null, afterRefusals.GetProperty("assigneeId").ValueKind); // nothing was written
        Assert.Equal(HttpStatusCode.OK, toHousekeeper.Status);
        Assert.Equal(housekeeper.UserId, toHousekeeper.Body.GetProperty("assigneeId").GetGuid());
        var ids = assignees.Body.EnumerateArray().Select(member => member.GetProperty("id").GetGuid()).ToList();
        Assert.Contains(housekeeper.UserId, ids);
        Assert.DoesNotContain(receptionist.UserId, ids);
        Assert.DoesNotContain(otherTenantHousekeeper.UserId, ids);
        Assert.DoesNotContain(otherPropertyHousekeeper.UserId, ids);
        Assert.All(assignees.Body.EnumerateArray(), member => Assert.False(string.IsNullOrEmpty(member.GetProperty("displayName").GetString())));
        Assert.Equal(HttpStatusCode.Forbidden, housekeeperListsAssignees.Status);
    }

    [Fact]
    public async Task H5_a_room_expecting_a_guest_today_comes_first_the_earliest_eta_before_the_later()
    {
        var hotel = await database.StayHotelAsync(Token, roomTypes: [("DBL", 2, 5)]);
        var rooms = hotel.Hotel.Type("DBL").RoomIds;
        await CheckedOutAsync(hotel, rooms[0]); // no arrival
        await CheckedOutAsync(hotel, rooms[1]); // arrival 18:00
        await CheckedOutAsync(hotel, rooms[2]); // arrival 13:00
        await AssignWhenReleasedAsync(hotel, await hotel.BookAsync(hotel.Today, 1, expectedArrivalTime: "18:00:00", cancellationToken: Token), rooms[1]);
        await AssignWhenReleasedAsync(hotel, await hotel.BookAsync(hotel.Today, 1, expectedArrivalTime: "13:00:00", cancellationToken: Token), rooms[2]);
        using var supervisor = await database.SignInAsync(hotel.Hotel.Tenant, "HKS", Token);

        var tasks = await Eventually.UntilAsync(
            () => supervisor.GetJsonAsync("/api/housekeeping/tasks", Token),
            response => response.Status == HttpStatusCode.OK && response.Body.EnumerateArray().Count(task => task.GetProperty("arrivalToday").GetBoolean()) == 2
                && response.Body.EnumerateArray().Count(task => task.GetProperty("type").GetString() == "Departure") == 3,
            Token);
        var departures = tasks.Body.EnumerateArray().Where(task => task.GetProperty("type").GetString() == "Departure").ToList();

        Assert.Equal([rooms[2], rooms[1], rooms[0]], departures.Select(task => task.GetProperty("roomId").GetGuid()));
        Assert.Equal("13:00:00", departures[0].GetProperty("expectedArrivalTime").GetString());
        Assert.Equal("18:00:00", departures[1].GetProperty("expectedArrivalTime").GetString());
        Assert.False(departures[2].GetProperty("arrivalToday").GetBoolean());
        Assert.Equal(departures[2].GetProperty("priorityScore").GetInt32() + 30, departures[0].GetProperty("priorityScore").GetInt32());
    }

    /// <summary>F7 releases the early leaver's remaining nights from <c>stay-checked-out</c> (asynchronous): retry until the room is free.</summary>
    private static async Task AssignWhenReleasedAsync(StayHotel hotel, (Guid ReservationId, Guid LineId) booking, Guid room)
    {
        var assigned = await Eventually.UntilAsync(
            () => hotel.Desk.PutJsonAsync($"/api/reservations/{booking.ReservationId}/lines/{booking.LineId}/room", new { roomId = room, allowTypeChange = false }, Token),
            response => response.Status == HttpStatusCode.OK,
            Token);
        Assert.Equal(HttpStatusCode.OK, assigned.Status);
    }

    private static Task<ApiResponse> AssignAsync(HttpClient supervisor, Guid task, Guid assignee) =>
        supervisor.PutJsonAsync($"/api/housekeeping/tasks/{task}/assignee", new { assigneeId = assignee }, Token);

    private static async Task CheckedOutAsync(StayHotel hotel, Guid room)
    {
        var booking = await hotel.ArrivalAsync(room, cancellationToken: Token);
        var stay = await hotel.CheckInAsync(booking, cancellationToken: Token);
        Assert.True(stay.Status == HttpStatusCode.Created, stay.ToString());
        var checkedOut = await hotel.Desk.PostJsonAsync($"/api/stays/{stay.Body.GetProperty("id").GetGuid()}/check-out", new { }, Token, Guid.NewGuid().ToString("N"));
        Assert.True(checkedOut.Status == HttpStatusCode.OK, checkedOut.ToString());
    }

    private static async Task<JsonElement> DepartureTaskAsync(HttpClient supervisor, Guid room)
    {
        var tasks = await Eventually.UntilAsync(
            () => supervisor.GetJsonAsync("/api/housekeeping/tasks", Token),
            response => response.Status == HttpStatusCode.OK
                && response.Body.EnumerateArray().Any(task => task.GetProperty("type").GetString() == "Departure" && task.GetProperty("roomId").GetGuid() == room),
            Token);
        return tasks.Body.EnumerateArray().Single(task => task.GetProperty("type").GetString() == "Departure" && task.GetProperty("roomId").GetGuid() == room);
    }

    private static async Task<Guid> DepartureTaskIdAsync(HttpClient supervisor, Guid room) => (await DepartureTaskAsync(supervisor, room)).GetProperty("id").GetGuid();
}
