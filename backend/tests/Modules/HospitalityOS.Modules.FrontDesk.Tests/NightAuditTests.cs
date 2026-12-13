using System.Globalization;
using System.Net;
using System.Text.Json;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.FrontDesk.Tests;

/// <summary>Task 1.12: minimal night audit — F8, F9, F10; steps persisted, resumable; room charges posted once (B3).</summary>
public sealed class NightAuditTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task F9_audit_marks_no_shows_posts_room_charges_snapshots_and_advances_the_date()
    {
        var (hotel, stay) = await HotelWithGuestAsync();
        var noShow = await hotel.BookAsync(hotel.Today, 2, cancellationToken: Token);

        var audit = await hotel.Manager.PostJsonAsync("/api/night-audits", new { }, Token);

        Assert.Equal(HttpStatusCode.OK, audit.Status);
        Assert.Equal("Completed", audit.Body.GetProperty("status").GetString());
        Assert.All(audit.Body.GetProperty("steps").EnumerateArray(), step => Assert.Equal("Completed", step.GetProperty("status").GetString()));
        Assert.Equal(Iso(hotel.Today.AddDays(1)), (await hotel.Desk.GetJsonAsync("/api/business-day", Token)).Body.GetProperty("date").GetString());

        // F9 + F10: the no-show is released and charged its first night from the snapshot policy.
        var missed = await hotel.ReservationAsync(noShow.ReservationId, Token);
        Assert.Equal("NoShow", missed.GetProperty("status").GetString());
        Assert.Equal("100.0000", missed.GetProperty("cancellationPenalty").GetProperty("amount").GetString());
        Assert.Equal("1,1", await SoldAsync(hotel, hotel.Today, hotel.Today.AddDays(1))); // the no-show released both nights; the 2-night guest stays

        // F9 step 3 → Billing: tonight's room charge on the in-house folio.
        var folio = await Eventually.UntilAsync(
            () => hotel.Desk.GetJsonAsync($"/api/folios?stayId={stay}", Token),
            response => response.Status == HttpStatusCode.OK && response.Body.GetProperty("entries").GetArrayLength() == 1,
            Token);
        Assert.Equal("100.0000", folio.Body.GetProperty("balance").GetProperty("amount").GetString());
        Assert.Equal("Room", folio.Body.GetProperty("entries")[0].GetProperty("category").GetString());

        var completed = Assert.Single(await database.EventsAsync("frontdesk", "frontdesk.night-audit-completed", hotel.Hotel.Tenant.TenantId, Token));
        Assert.Equal(1, completed.GetProperty("roomsOccupied").GetInt32());
        Assert.Equal(1, completed.GetProperty("noShows").GetInt32());

        // Reservations reads the new business date from its local copy: the audited day is in the past now.
        var search = await Eventually.UntilAsync(
            () => hotel.Desk.GetJsonAsync($"/api/availability?arrival={Iso(hotel.Today)}&departure={Iso(hotel.Today.AddDays(1))}&adults=1", Token),
            response => response.Code == "reservations.arrival_in_the_past",
            Token);
        Assert.Equal("reservations.arrival_in_the_past", search.Code);
    }

    [Fact]
    public async Task F8_a_second_audit_of_the_same_day_is_refused_and_the_next_day_waits_for_the_calendar()
    {
        var (hotel, _) = await HotelWithGuestAsync();
        await hotel.Manager.PostJsonAsync("/api/night-audits", new { }, Token);

        var tooEarly = await hotel.Manager.PostJsonAsync("/api/night-audits", new { }, Token);

        Assert.Equal("frontdesk.night_audit_too_early", tooEarly.Code);
        Assert.Equal(Iso(hotel.Today.AddDays(1)), (await hotel.Desk.GetJsonAsync("/api/business-day", Token)).Body.GetProperty("date").GetString());
    }

    [Fact]
    public async Task F9_a_failed_audit_keeps_its_completed_steps_blocks_the_desk_and_resumes_posting_each_room_charge_once()
    {
        var (hotel, stay) = await HotelWithGuestAsync();
        JsonElement failed;
        await using (await FaultInjection.FailOnAsync(database, "frontdesk.daily_figures", "INSERT", hotel.Hotel.Tenant.TenantId, Token))
        {
            failed = (await hotel.Manager.PostJsonAsync("/api/night-audits", new { }, Token)).Body;
        }

        Assert.Equal("Failed", failed.GetProperty("status").GetString());
        Assert.Equal(["Completed", "Completed", "Completed", "Failed", "Pending"], failed.GetProperty("steps").EnumerateArray().Select(step => step.GetProperty("status").GetString()));

        // While the day is being audited: no second start (double start rejected) and no check-in.
        var secondStart = await hotel.Manager.PostJsonAsync("/api/night-audits", new { }, Token);
        Assert.Equal("frontdesk.night_audit_running", secondStart.Code);
        var walkIn = await hotel.Desk.PostJsonAsync(
            "/api/stays/walk-in",
            new { roomId = hotel.Hotel.Type("DBL").RoomIds[1], departure = hotel.Today.AddDays(1), ratePlanId = hotel.Rates.BasePlanId, adults = 1, children = 0, booker = new { firstName = "Ada", lastName = "Byron", language = "en", vipLevel = 0 } },
            Token,
            Guid.NewGuid().ToString("N"));
        Assert.Equal("frontdesk.night_audit_running", walkIn.Code);

        // Simulate a crash that lost step 3's bookkeeping: the room charges will be emitted a second time on resume.
        await database.ExecuteAsSuperuserAsync("DELETE FROM frontdesk.room_charges_emitted WHERE tenant_id = @t", Token, ("t", hotel.Hotel.Tenant.TenantId.Value));
        await database.ExecuteAsSuperuserAsync("UPDATE frontdesk.night_audit_steps SET status = 'Pending' WHERE tenant_id = @t AND number = 3", Token, ("t", hotel.Hotel.Tenant.TenantId.Value));

        var resumed = await hotel.Manager.PostJsonAsync($"/api/night-audits/{failed.GetProperty("id").GetGuid()}/resume", new { }, Token);

        Assert.Equal("Completed", resumed.Body.GetProperty("status").GetString());
        Assert.Equal(Iso(hotel.Today.AddDays(1)), (await hotel.Desk.GetJsonAsync("/api/business-day", Token)).Body.GetProperty("date").GetString());

        // Both room-charge-due events are delivered; B3 lets exactly one charge through.
        await Eventually.UntilAsync(
            () => SqlHelpers.ScalarAsync<long>(
                database.SuperuserConnectionString,
                "SELECT count(*) FROM frontdesk.outbox_messages WHERE tenant_id = @t AND type = 'frontdesk.room-charge-due' AND status = 'Processed'",
                Token,
                ("t", hotel.Hotel.Tenant.TenantId.Value)),
            processed => processed == 2,
            Token);
        Assert.Equal(1L, await SqlHelpers.ScalarAsync<long>(
            database.SuperuserConnectionString,
            "SELECT count(*) FROM billing.folio_entries e JOIN billing.folios f ON f.id = e.folio_id WHERE f.stay_id = @s AND e.source_type = 'RoomCharge'",
            Token,
            ("s", stay)));

        // Re-running a completed audit is a no-op.
        var again = await hotel.Manager.PostJsonAsync($"/api/night-audits/{failed.GetProperty("id").GetGuid()}/resume", new { }, Token);
        Assert.Equal(resumed.Body.GetProperty("completedAt").GetString(), again.Body.GetProperty("completedAt").GetString());
    }

    [Fact]
    public async Task Receptionists_do_not_run_the_night_audit_by_default()
    {
        var (hotel, _) = await HotelWithGuestAsync();

        var response = await hotel.Desk.PostJsonAsync("/api/night-audits", new { }, Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.Status);
    }

    private async Task<(StayHotel Hotel, Guid Stay)> HotelWithGuestAsync()
    {
        var hotel = await database.StayHotelAsync(Token);
        var booking = await hotel.ArrivalAsync(hotel.Hotel.Type("DBL").RoomIds[0], nights: 2, cancellationToken: Token);
        var stay = await hotel.CheckInAsync(booking, cancellationToken: Token);
        Assert.True(stay.Status == HttpStatusCode.Created, stay.ToString());
        return (hotel, stay.Body.GetProperty("id").GetGuid());
    }

    private static string Iso(DateOnly date) => date.ToString("O", CultureInfo.InvariantCulture);

    private async Task<string> SoldAsync(StayHotel hotel, params DateOnly[] nights)
    {
        var sold = new List<int>();
        foreach (var night in nights)
        {
            sold.Add(await SqlHelpers.ScalarAsync<int>(
                database.SuperuserConnectionString,
                "SELECT sold FROM reservations.room_type_inventory WHERE room_type_id = @type AND date = @date",
                Token,
                ("type", hotel.Type("DBL")),
                ("date", night)));
        }

        return string.Join(',', sold);
    }
}
