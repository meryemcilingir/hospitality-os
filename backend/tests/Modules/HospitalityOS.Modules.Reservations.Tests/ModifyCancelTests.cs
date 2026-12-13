using System.Net;
using System.Text.Json;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.Reservations.Tests;

/// <summary>Task 1.6: modification as atomic release-and-reconsume (R5) with R10 pricing; cancellation with penalty (R4).</summary>
public sealed class ModifyCancelTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task R5_moving_the_stay_releases_old_nights_and_consumes_new_ones()
    {
        var booking = await Bookings.HotelAsync(database, Token);
        var arrival = booking.Today.AddDays(10);
        var created = await booking.BookAsync(arrival, 2, cancellationToken: Token);

        var modified = await ModifyAsync(booking, created, arrival.AddDays(1), arrival.AddDays(4));

        Assert.Equal(HttpStatusCode.OK, modified.Status);
        Assert.Equal("0,1,1,1,0", await booking.SoldAsync("DBL", Token, arrival, arrival.AddDays(1), arrival.AddDays(2), arrival.AddDays(3), arrival.AddDays(4)));
        Assert.Equal("300.0000", Bookings.Amount(modified.Body.GetProperty("total")));
    }

    [Fact]
    public async Task R5_a_modification_that_cannot_be_satisfied_leaves_the_original_unchanged()
    {
        var booking = await Bookings.HotelAsync(database, Token, "REC", ("DBL", 2, 1), ("STE", 3, 1));
        var arrival = booking.Today.AddDays(10);
        var created = await booking.BookAsync(arrival, 2, cancellationToken: Token);
        await booking.BookAsync(arrival.AddDays(2), 1, cancellationToken: Token); // the only DBL on the third night

        var extended = await ModifyAsync(booking, created, arrival, arrival.AddDays(3));
        var read = await booking.Client.GetJsonAsync($"/api/reservations/{Id(created)}", Token);

        Assert.Equal("reservations.no_availability", extended.Code);
        Assert.Equal(Bookings.Iso(arrival.AddDays(2)), read.Body.GetProperty("departure").GetString());
        Assert.Equal(created.GetProperty("version").GetUInt32(), read.Body.GetProperty("version").GetUInt32());
        Assert.Equal("1,1,1", await booking.SoldAsync("DBL", Token, arrival, arrival.AddDays(1), arrival.AddDays(2)));
    }

    [Fact]
    public async Task R10_remaining_nights_keep_their_snapshot_price_and_new_nights_take_the_current_rate()
    {
        var booking = await Bookings.HotelAsync(database, Token);
        var arrival = booking.Today.AddDays(10);
        var created = await booking.BookAsync(arrival, 2, cancellationToken: Token);
        using var manager = await database.SignInAsync(booking.Hotel.Tenant, "GM", Token);
        await manager.PutJsonAsync(
            $"/api/rate-plans/{booking.Rates.BasePlanId}/daily-rates",
            new { roomTypeIds = new[] { booking.Type("DBL") }, from = arrival, to = arrival.AddDays(5), amount = RateTests.Money("130") },
            Token);

        var modified = await ModifyAsync(booking, created, arrival, arrival.AddDays(3));

        Assert.Equal("100.0000,100.0000,130.0000", Bookings.Nights(modified.Body.GetProperty("lines")[0]));
    }

    [Fact]
    public async Task R10_changing_the_room_type_or_plan_reprices_the_line_and_a_new_plan_renews_the_policy()
    {
        var booking = await Bookings.HotelAsync(database, Token);
        var arrival = booking.Today.AddDays(10);
        var created = await booking.BookAsync(arrival, 2, cancellationToken: Token);
        using var manager = await database.SignInAsync(booking.Hotel.Tenant, "GM", Token);
        await manager.PutJsonAsync(
            $"/api/rate-plans/{booking.Rates.BasePlanId}/daily-rates",
            new { roomTypeIds = new[] { booking.Type("STE") }, from = arrival, to = arrival.AddDays(1), amount = RateTests.Money("200") },
            Token);
        var nonRefundable = await manager.PostJsonAsync(
            "/api/cancellation-policies",
            new { code = "NONREF", name = "Non-refundable", freeUntilHoursBeforeArrival = 0, penaltyType = "Percent", penaltyValue = 100m },
            Token);
        await manager.PutJsonAsync(
            $"/api/rate-plans/{booking.Rates.DerivedPlanId}",
            new { code = "NRF", name = "Non-refundable", mealPlan = "RoomOnly", cancellationPolicyId = nonRefundable.Body.GetProperty("id").GetGuid(), percentOff = 15m, isActive = true },
            Token);

        var toSuite = await ModifyAsync(booking, created, arrival, arrival.AddDays(2), type: "STE");
        var toNrf = await ModifyAsync(booking, toSuite.Body, arrival, arrival.AddDays(2), type: "STE", plan: booking.Rates.DerivedPlanId);

        Assert.Equal("200.0000,200.0000", Bookings.Nights(toSuite.Body.GetProperty("lines")[0]));
        Assert.Equal("FLEX", toSuite.Body.GetProperty("lines")[0].GetProperty("cancellationPolicy").GetProperty("code").GetString());
        Assert.Equal("170.0000,170.0000", Bookings.Nights(toNrf.Body.GetProperty("lines")[0]));
        Assert.Equal("NONREF", toNrf.Body.GetProperty("lines")[0].GetProperty("cancellationPolicy").GetProperty("code").GetString());
        Assert.Equal("0,0", await booking.SoldAsync("DBL", Token, arrival, arrival.AddDays(1)));
        Assert.Equal("1,1", await booking.SoldAsync("STE", Token, arrival, arrival.AddDays(1)));
    }

    [Fact]
    public async Task R9_and_stale_versions_are_refused_on_modification()
    {
        var booking = await Bookings.HotelAsync(database, Token);
        var arrival = booking.Today.AddDays(10);
        var created = await booking.BookAsync(arrival, 2, cancellationToken: Token);
        var first = await ModifyAsync(booking, created, arrival, arrival.AddDays(1));

        var stale = await ModifyAsync(booking, created, arrival, arrival.AddDays(3));
        var crowded = await ModifyAsync(booking, first.Body, arrival, arrival.AddDays(1), children: 1);

        Assert.Equal(HttpStatusCode.Conflict, stale.Status);
        Assert.Equal("reservations.stale_version", stale.Code);
        Assert.Equal("reservations.occupancy_exceeded", crowded.Code);
    }

    [Fact]
    public async Task R4_cancelling_inside_the_free_period_costs_nothing_and_releases_every_night()
    {
        var booking = await Bookings.HotelAsync(database, Token);
        var arrival = booking.Today.AddDays(10);
        var created = await booking.BookAsync(arrival, 3, cancellationToken: Token);

        var cancelled = await booking.Client.PostJsonAsync($"/api/reservations/{Id(created)}/cancellation", new { }, Token);
        var again = await booking.Client.PostJsonAsync($"/api/reservations/{Id(created)}/cancellation", new { }, Token);
        var events = await database.EventsAsync("reservations", "reservations.reservation-cancelled", booking.Hotel.Tenant.TenantId, Token);

        Assert.Equal("Cancelled", cancelled.Body.GetProperty("status").GetString());
        Assert.Equal("0.0000", Bookings.Amount(cancelled.Body.GetProperty("cancellationPenalty")));
        Assert.Equal("0,0,0", await booking.SoldAsync("DBL", Token, arrival, arrival.AddDays(1), arrival.AddDays(2)));
        Assert.Equal("reservations.not_confirmed", again.Code);
        Assert.Equal(0m, Assert.Single(events).GetProperty("penaltyAmount").GetDecimal());
    }

    [Fact]
    public async Task R4_cancelling_late_charges_the_snapshot_policy_even_after_the_policy_changed()
    {
        var booking = await Bookings.HotelAsync(database, Token);
        var arrival = booking.Today.AddDays(1); // FLEX: free until 48 h before arrival → already late
        var created = await booking.BookAsync(arrival, 2, plan: booking.Rates.DerivedPlanId, cancellationToken: Token);
        using var manager = await database.SignInAsync(booking.Hotel.Tenant, "GM", Token);
        await manager.PutJsonAsync(
            $"/api/cancellation-policies/{booking.Rates.PolicyId}",
            new { code = "FLEX", name = "Now free", freeUntilHoursBeforeArrival = 0, penaltyType = "Fixed", penaltyValue = 1m },
            Token);

        var cancelled = await booking.Client.PostJsonAsync($"/api/reservations/{Id(created)}/cancellation", new { }, Token);

        Assert.Equal("85.0000", Bookings.Amount(cancelled.Body.GetProperty("cancellationPenalty"))); // first night of the snapshot
        Assert.Equal("0,0", await booking.SoldAsync("DBL", Token, arrival, arrival.AddDays(1)));
    }

    [Fact]
    public async Task Housekeeping_supervisor_may_not_modify_or_cancel()
    {
        var booking = await Bookings.HotelAsync(database, Token);
        var created = await booking.BookAsync(booking.Today.AddDays(5), 1, cancellationToken: Token);
        using var supervisor = await database.SignInAsync(booking.Hotel.Tenant, "HKS", Token);

        var cancel = await supervisor.PostJsonAsync($"/api/reservations/{Id(created)}/cancellation", new { }, Token);

        Assert.Equal(HttpStatusCode.Forbidden, cancel.Status);
    }

    private static Guid Id(JsonElement reservation) => reservation.GetProperty("id").GetGuid();

    private static Task<ApiResponse> ModifyAsync(BookingHotel booking, JsonElement reservation, DateOnly arrival, DateOnly departure, string type = "DBL", Guid? plan = null, int children = 0)
    {
        var line = reservation.GetProperty("lines")[0];
        return booking.Client.PutJsonAsync(
            $"/api/reservations/{Id(reservation)}",
            new
            {
                version = reservation.GetProperty("version").GetUInt32(),
                arrival,
                departure,
                lines = new[] { new { lineId = line.GetProperty("id").GetGuid(), roomTypeId = booking.Type(type), ratePlanId = plan ?? line.GetProperty("ratePlanId").GetGuid(), adults = 2, children } },
            },
            Token);
    }
}
