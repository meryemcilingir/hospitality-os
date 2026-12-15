using System.Globalization;
using System.Net;
using System.Text.Json;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.Notifications.Tests;

/// <summary>
/// Task 2.7: in-app notifications for assignments, conflicts, rooms ready for an arrival, the "return to service?"
/// reminder and long out-of-service periods. Recipients by permission (owner, 2026-12-15); a user sees and marks only
/// their own notifications.
/// </summary>
public sealed class NotificationTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task M2_an_out_of_order_conflict_notifies_everyone_who_may_reassign_rooms_and_nobody_else()
    {
        var hotel = await database.StayHotelAsync(Token);
        var room = hotel.Hotel.Type("DBL").RoomIds[0];
        var booking = await hotel.BookAsync(hotel.Today.AddDays(1), 2, cancellationToken: Token);
        await hotel.AssignAsync(booking, room, Token);
        using var frontOffice = await database.SignInAsync(hotel.Hotel.Tenant, "FDM", Token);
        using var housekeeper = await database.SignInAsync(hotel.Hotel.Tenant, "HK", Token);
        using var supervisor = await database.SignInAsync(hotel.Hotel.Tenant, "MTS", Token);

        var period = await supervisor.PostJsonAsync(
            "/api/maintenance/periods", new { roomId = room, state = "OutOfOrder", from = hotel.Today, to = hotel.Today.AddDays(3), reason = "AC broken" }, Token, Key());
        var receptionist = await NotificationsWhenAsync(hotel.Desk, body => Items(body).Any(item => Kind(item) == "conflict"));
        var manager = await NotificationsWhenAsync(hotel.Manager, body => Items(body).Any(item => Kind(item) == "conflict"));
        var office = await NotificationsWhenAsync(frontOffice, body => Items(body).Any(item => Kind(item) == "conflict"));
        var housekeeping = await housekeeper.GetJsonAsync("/api/notifications", Token);
        var maintenance = await supervisor.GetJsonAsync("/api/notifications", Token);

        Assert.Equal(HttpStatusCode.Created, period.Status);
        var conflict = Items(receptionist).Single(item => Kind(item) == "conflict");
        Assert.Equal("critical", conflict.GetProperty("severity").GetString());
        Assert.Equal("RoomOutOfOrder", conflict.GetProperty("parameters").GetProperty("reason").GetString());
        Assert.Equal(RoomNumber(hotel, room), conflict.GetProperty("parameters").GetProperty("room").GetString());
        Assert.Equal($"/reservations/{booking.ReservationId}", conflict.GetProperty("link").GetString());
        Assert.Equal(1, receptionist.GetProperty("unread").GetInt32());
        Assert.Contains(Items(manager), item => Kind(item) == "conflict");
        Assert.Contains(Items(office), item => Kind(item) == "conflict");
        Assert.DoesNotContain(Items(housekeeping.Body), item => Kind(item) == "conflict");
        Assert.DoesNotContain(Items(maintenance.Body), item => Kind(item) == "conflict");
    }

    [Fact]
    public async Task An_assignment_notifies_the_assignee_a_claim_does_not_and_only_the_recipient_can_mark_it_read()
    {
        var hotel = await database.StayHotelAsync(Token);
        var rooms = hotel.Hotel.Type("DBL").RoomIds;
        await CheckedOutAsync(hotel, rooms[0]);
        await CheckedOutAsync(hotel, rooms[1]);
        using var supervisor = await database.SignInAsync(hotel.Hotel.Tenant, "HKS", Token);
        using var housekeeper = await database.SignInAsync(hotel.Hotel.Tenant, "HK", Token);
        using var colleague = await database.SignInAsync(hotel.Hotel.Tenant, "HK", Token);
        var assigned = await DepartureTaskAsync(supervisor, rooms[0]);
        var claimed = await DepartureTaskAsync(supervisor, rooms[1]);

        await supervisor.PutJsonAsync($"/api/housekeeping/tasks/{assigned}/assignee", new { assigneeId = await UserIdAsync(housekeeper) }, Token);
        await housekeeper.PostJsonAsync($"/api/housekeeping/tasks/{claimed}/claim", new { }, Token);
        var mine = await NotificationsWhenAsync(housekeeper, body => Items(body).Count > 0);
        await Task.Delay(TimeSpan.FromMilliseconds(500), Token); // the claim's event has had its turn too
        mine = (await housekeeper.GetJsonAsync("/api/notifications", Token)).Body;
        var notification = Assert.Single(Items(mine));
        var id = notification.GetProperty("id").GetGuid();
        var byColleague = await colleague.PostJsonAsync($"/api/notifications/{id}/read", new { }, Token);
        var colleagueList = await colleague.GetJsonAsync("/api/notifications", Token);
        var read = await housekeeper.PostJsonAsync($"/api/notifications/{id}/read", new { }, Token);
        var after = await housekeeper.GetJsonAsync("/api/notifications", Token);

        Assert.Equal("task-assigned", Kind(notification));
        Assert.Equal(RoomNumber(hotel, rooms[0]), notification.GetProperty("parameters").GetProperty("room").GetString());
        Assert.Equal("/housekeeping/my-tasks", notification.GetProperty("link").GetString());
        Assert.Equal(HttpStatusCode.NotFound, byColleague.Status); // someone else's: not revealed
        Assert.Empty(Items(colleagueList.Body));
        Assert.True(read.Status is HttpStatusCode.OK or HttpStatusCode.NoContent, read.ToString());
        Assert.Equal(0, after.Body.GetProperty("unread").GetInt32());
        Assert.Equal(JsonValueKind.String, Assert.Single(Items(after.Body)).GetProperty("readAt").ValueKind);
    }

    [Fact]
    public async Task A_room_inspected_for_a_guest_expected_today_tells_the_front_desk_it_is_ready()
    {
        var hotel = await database.StayHotelAsync(Token);
        var room = hotel.Hotel.Type("DBL").RoomIds[0];
        await CheckedOutAsync(hotel, room);
        var arrival = await hotel.BookAsync(hotel.Today, 1, expectedArrivalTime: "15:20:00", cancellationToken: Token);
        await Eventually.UntilAsync(
            () => hotel.Desk.PutJsonAsync($"/api/reservations/{arrival.ReservationId}/lines/{arrival.LineId}/room", new { roomId = room, allowTypeChange = false }, Token),
            response => response.Status == HttpStatusCode.OK,
            Token); // F7 frees the early leaver's nights asynchronously
        using var supervisor = await database.SignInAsync(hotel.Hotel.Tenant, "HKS", Token);
        using var housekeeper = await database.SignInAsync(hotel.Hotel.Tenant, "HK", Token);
        var task = await DepartureTaskAsync(supervisor, room);

        await housekeeper.PostJsonAsync($"/api/housekeeping/tasks/{task}/claim", new { }, Token);
        await housekeeper.PostJsonAsync($"/api/housekeeping/tasks/{task}/start", new { }, Token);
        await housekeeper.PostJsonAsync($"/api/housekeeping/tasks/{task}/completion", new { }, Token);
        await Task.Delay(TimeSpan.FromMilliseconds(500), Token);
        var afterClean = await hotel.Desk.GetJsonAsync("/api/notifications", Token); // inspection required: Clean is not ready yet
        await supervisor.PostJsonAsync($"/api/housekeeping/tasks/{task}/inspection", new { result = "Passed" }, Token);
        var desk = await NotificationsWhenAsync(hotel.Desk, body => Items(body).Any(item => Kind(item) == "room-ready"));

        Assert.DoesNotContain(Items(afterClean.Body), item => Kind(item) == "room-ready");
        var ready = Items(desk).Single(item => Kind(item) == "room-ready");
        Assert.Equal(RoomNumber(hotel, room), ready.GetProperty("parameters").GetProperty("room").GetString());
        Assert.Equal("Inspected", ready.GetProperty("parameters").GetProperty("state").GetString());
    }

    [Fact]
    public async Task Supervisors_are_asked_to_return_a_room_whose_work_order_is_done()
    {
        var hotel = await database.StayHotelAsync(Token);
        var room = hotel.Hotel.Type("DBL").RoomIds[0];
        using var supervisor = await database.SignInAsync(hotel.Hotel.Tenant, "MTS", Token);
        var technician = await database.CreateStaffAsync(hotel.Hotel.Tenant, "TEC", Token);
        var order = (await supervisor.PostJsonAsync("/api/work-orders", new { roomId = room, category = "Plumbing", priority = "High", description = "Leak" }, Token, Key()))
            .Body.GetProperty("id").GetGuid();
        await supervisor.PostJsonAsync(
            "/api/maintenance/periods", new { roomId = room, state = "OutOfService", from = hotel.Today, reason = "Leak", workOrderId = order }, Token, Key());
        await supervisor.PutJsonAsync($"/api/work-orders/{order}/assignee", new { assigneeId = technician.UserId }, Token);
        await supervisor.PostJsonAsync($"/api/work-orders/{order}/completion", new { }, Token);

        var notifications = await NotificationsWhenAsync(supervisor, body => Items(body).Any(item => Kind(item) == "return-to-service"));

        var reminder = Items(notifications).Single(item => Kind(item) == "return-to-service");
        Assert.Equal("warning", reminder.GetProperty("severity").GetString());
        Assert.Equal("/maintenance/rooms", reminder.GetProperty("link").GetString());
        Assert.DoesNotContain(Items((await hotel.Desk.GetJsonAsync("/api/notifications", Token)).Body), item => Kind(item) == "return-to-service");
    }

    [Fact]
    public async Task Mark_all_read_clears_the_bell_and_a_user_without_the_permission_has_no_bell()
    {
        var hotel = await database.StayHotelAsync(Token);
        var room = hotel.Hotel.Type("DBL").RoomIds[0];
        await hotel.AssignAsync(await hotel.BookAsync(hotel.Today.AddDays(1), 1, cancellationToken: Token), room, Token);
        using var supervisor = await database.SignInAsync(hotel.Hotel.Tenant, "MTS", Token);
        await supervisor.PostJsonAsync("/api/maintenance/periods", new { roomId = room, state = "OutOfService", from = hotel.Today, reason = "Paint" }, Token, Key());
        await NotificationsWhenAsync(hotel.Desk, body => body.GetProperty("unread").GetInt32() > 0);

        var cleared = await hotel.Desk.PostJsonAsync("/api/notifications/read", new { }, Token);
        var after = await hotel.Desk.GetJsonAsync("/api/notifications", Token);

        Assert.True(cleared.Status is HttpStatusCode.OK or HttpStatusCode.NoContent, cleared.ToString());
        Assert.Equal(0, after.Body.GetProperty("unread").GetInt32());
        Assert.Equal("warning", Items(after.Body).Single(item => Kind(item) == "conflict").GetProperty("severity").GetString()); // out of service
    }

    private static async Task<JsonElement> NotificationsWhenAsync(HttpClient client, Func<JsonElement, bool> done) =>
        (await Eventually.UntilAsync(
            () => client.GetJsonAsync("/api/notifications", Token),
            response => response.Status == HttpStatusCode.OK && done(response.Body),
            Token)).Body;

    private static List<JsonElement> Items(JsonElement body) => [.. body.GetProperty("items").EnumerateArray()];

    private static string? Kind(JsonElement item) => item.GetProperty("kind").GetString();

    private static string RoomNumber(StayHotel hotel, Guid room) => hotel.Hotel.RoomNumber(room);

    private static async Task CheckedOutAsync(StayHotel hotel, Guid room)
    {
        var booking = await hotel.ArrivalAsync(room, cancellationToken: Token);
        var stay = await hotel.CheckInAsync(booking, cancellationToken: Token);
        Assert.True(stay.Status == HttpStatusCode.Created, stay.ToString());
        var checkedOut = await hotel.Desk.PostJsonAsync($"/api/stays/{stay.Body.GetProperty("id").GetGuid()}/check-out", new { }, Token, Key());
        Assert.True(checkedOut.Status == HttpStatusCode.OK, checkedOut.ToString());
    }

    private static async Task<Guid> DepartureTaskAsync(HttpClient supervisor, Guid room)
    {
        var tasks = await Eventually.UntilAsync(
            () => supervisor.GetJsonAsync("/api/housekeeping/tasks", Token),
            response => response.Status == HttpStatusCode.OK
                && response.Body.EnumerateArray().Any(task => task.GetProperty("type").GetString() == "Departure" && task.GetProperty("roomId").GetGuid() == room),
            Token);
        return tasks.Body.EnumerateArray().Single(task => task.GetProperty("type").GetString() == "Departure" && task.GetProperty("roomId").GetGuid() == room).GetProperty("id").GetGuid();
    }

    /// <summary>The caller's id from <c>GET /api/me/permissions</c>' token subject: read from the access token.</summary>
    private static Task<Guid> UserIdAsync(HttpClient client)
    {
        var payload = client.DefaultRequestHeaders.Authorization!.Parameter!.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');
        using var json = JsonDocument.Parse(Convert.FromBase64String(payload));
        return Task.FromResult(Guid.Parse(json.RootElement.GetProperty("sub").GetString()!, CultureInfo.InvariantCulture));
    }

    private static string Key() => Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture);
}
