using System.Net;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.Reservations.Tests;

/// <summary>Cancellation policies, rate plans (BAR + derived percent off) and the daily rate grid through HTTP.</summary>
public sealed class RateTests(PostgresFixture database)
{
    private static readonly int[] _weekend = [6, 7];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task One_base_plan_per_property_and_derived_plans_need_it()
    {
        var hotel = await database.SeedHotelAsync(await database.CreateTenantAsync(Token), Token);
        using var client = await database.SignInAsync(hotel.Tenant, "FDM", Token);
        var policy = await CreatePolicyAsync(client);

        var derivedFirst = await client.PostJsonAsync("/api/rate-plans", Plan("NRF", policy, 15m), Token);
        var bar = await client.PostJsonAsync("/api/rate-plans", Plan("BAR", policy, null), Token);
        var secondBase = await client.PostJsonAsync("/api/rate-plans", Plan("BAR2", policy, null), Token);
        var derived = await client.PostJsonAsync("/api/rate-plans", Plan("NRF", policy, 15m), Token);
        var list = await client.GetJsonAsync("/api/rate-plans", Token);

        Assert.Equal("reservations.base_rate_plan_missing", derivedFirst.Code);
        Assert.Equal(HttpStatusCode.Created, bar.Status);
        Assert.Equal("reservations.base_rate_plan_exists", secondBase.Code);
        Assert.Equal(HttpStatusCode.Created, derived.Status);
        Assert.Equal(bar.Body.GetProperty("id").GetGuid(), derived.Body.GetProperty("parentRatePlanId").GetGuid());
        Assert.Equal("PercentOff", derived.Body.GetProperty("derivation").GetString());
        Assert.Equal(["BAR", "NRF"], list.Body.EnumerateArray().Select(plan => plan.GetProperty("code").GetString()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(12.345)]
    public async Task Percent_off_must_be_between_0_and_100_with_two_decimals(double percentOff)
    {
        var hotel = await database.SeedHotelAsync(await database.CreateTenantAsync(Token), Token);
        using var client = await database.SignInAsync(hotel.Tenant, "GM", Token);
        var policy = await CreatePolicyAsync(client);
        await client.PostJsonAsync("/api/rate-plans", Plan("BAR", policy, null), Token);

        var response = await client.PostJsonAsync("/api/rate-plans", Plan("NRF", policy, (decimal)percentOff), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.True(response.Body.GetProperty("errors").TryGetProperty("percentOff", out _), response.ToString());
    }

    [Fact]
    public async Task Rate_grid_sets_base_prices_and_derives_percent_off_per_night()
    {
        var hotel = await database.SeedHotelAsync(await database.CreateTenantAsync(Token), Token, roomTypes: [("DBL", 2, 2), ("STE", 3, 1)]);
        using var client = await database.SignInAsync(hotel.Tenant, "GM", Token);
        var (bar, nrf) = await CreatePlansAsync(client, percentOff: 10m);
        var from = RateSeed.LocalToday().AddDays(1);

        var set = await client.PutJsonAsync(
            $"/api/rate-plans/{bar}/daily-rates",
            new { roomTypeIds = new[] { hotel.Type("DBL").Id }, from, to = from.AddDays(6), amount = Money("123.45") },
            Token);
        var barGrid = await client.GetJsonAsync($"/api/rate-plans/{bar}/daily-rates?from={from:O}&to={from.AddDays(6):O}", Token);
        var nrfGrid = await client.GetJsonAsync($"/api/rate-plans/{nrf}/daily-rates?from={from:O}&to={from:O}", Token);

        Assert.Equal(7, set.Body.GetProperty("ratesWritten").GetInt32());
        var dbl = barGrid.Body.GetProperty("roomTypes").EnumerateArray().Single(row => row.GetProperty("code").GetString() == "DBL");
        Assert.All(dbl.GetProperty("rates").EnumerateArray(), cell => Assert.Equal("123.4500", cell.GetProperty("amount").GetProperty("amount").GetString()));
        var ste = barGrid.Body.GetProperty("roomTypes").EnumerateArray().Single(row => row.GetProperty("code").GetString() == "STE");
        Assert.All(ste.GetProperty("rates").EnumerateArray(), cell => Assert.Equal(System.Text.Json.JsonValueKind.Null, cell.GetProperty("amount").ValueKind));

        // 123.45 × 0.90 = 111.105 → kept to 4 decimals (Money.Multiply rounds half away from zero at the 4th).
        var derivedCell = nrfGrid.Body.GetProperty("roomTypes").EnumerateArray().Single(row => row.GetProperty("code").GetString() == "DBL").GetProperty("rates")[0];
        Assert.Equal("111.1050", derivedCell.GetProperty("amount").GetProperty("amount").GetString());
    }

    [Fact]
    public async Task Rate_grid_edits_only_the_selected_weekdays_and_overwrites()
    {
        var hotel = await database.SeedHotelAsync(await database.CreateTenantAsync(Token), Token);
        using var client = await database.SignInAsync(hotel.Tenant, "GM", Token);
        var (bar, _) = await CreatePlansAsync(client);
        var from = RateSeed.LocalToday().AddDays(1);
        var type = hotel.Type("DBL").Id;
        await client.PutJsonAsync($"/api/rate-plans/{bar}/daily-rates", new { roomTypeIds = new[] { type }, from, to = from.AddDays(13), amount = Money("100") }, Token);

        var weekend = await client.PutJsonAsync(
            $"/api/rate-plans/{bar}/daily-rates",
            new { roomTypeIds = new[] { type }, from, to = from.AddDays(13), daysOfWeek = _weekend, amount = Money("140") },
            Token);
        var grid = await client.GetJsonAsync($"/api/rate-plans/{bar}/daily-rates?from={from:O}&to={from.AddDays(13):O}", Token);

        Assert.Equal(4, weekend.Body.GetProperty("ratesWritten").GetInt32());
        foreach (var cell in grid.Body.GetProperty("roomTypes")[0].GetProperty("rates").EnumerateArray())
        {
            var date = DateOnly.Parse(cell.GetProperty("date").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
            var expected = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? "140.0000" : "100.0000";
            Assert.Equal(expected, cell.GetProperty("amount").GetProperty("amount").GetString());
        }
    }

    [Fact]
    public async Task Rate_grid_refuses_foreign_currency_past_dates_derived_plans_and_unknown_room_types()
    {
        var hotel = await database.SeedHotelAsync(await database.CreateTenantAsync(Token), Token);
        var other = await database.SeedHotelAsync(await database.CreateTenantAsync(Token), Token);
        using var client = await database.SignInAsync(hotel.Tenant, "GM", Token);
        var (bar, nrf) = await CreatePlansAsync(client);
        var today = RateSeed.LocalToday();
        var type = hotel.Type("DBL").Id;

        var usd = await client.PutJsonAsync($"/api/rate-plans/{bar}/daily-rates", new { roomTypeIds = new[] { type }, from = today, to = today, amount = Money("100", "USD") }, Token);
        var past = await client.PutJsonAsync($"/api/rate-plans/{bar}/daily-rates", new { roomTypeIds = new[] { type }, from = today.AddDays(-1), to = today, amount = Money("100") }, Token);
        var derived = await client.PutJsonAsync($"/api/rate-plans/{nrf}/daily-rates", new { roomTypeIds = new[] { type }, from = today, to = today, amount = Money("100") }, Token);
        var foreignType = await client.PutJsonAsync($"/api/rate-plans/{bar}/daily-rates", new { roomTypeIds = new[] { other.Type("DBL").Id }, from = today, to = today, amount = Money("100") }, Token);
        var tooLong = await client.PutJsonAsync($"/api/rate-plans/{bar}/daily-rates", new { roomTypeIds = new[] { type }, from = today, to = today.AddDays(731), amount = Money("100") }, Token);
        var zero = await client.PutJsonAsync($"/api/rate-plans/{bar}/daily-rates", new { roomTypeIds = new[] { type }, from = today, to = today, amount = Money("0") }, Token);

        Assert.Equal("reservations.currency_mismatch", usd.Code);
        Assert.Equal("reservations.rates_in_the_past", past.Code);
        Assert.Equal("reservations.rate_plan_derived", derived.Code);
        Assert.Equal("reservations.room_type_not_found", foreignType.Code);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.Status);
        Assert.Equal(HttpStatusCode.BadRequest, zero.Status);
    }

    [Fact]
    public async Task Cancellation_policy_penalties_are_validated_and_codes_unique()
    {
        var hotel = await database.SeedHotelAsync(await database.CreateTenantAsync(Token), Token);
        using var client = await database.SignInAsync(hotel.Tenant, "GM", Token);
        await CreatePolicyAsync(client);

        var duplicate = await client.PostJsonAsync("/api/cancellation-policies", Policy("FLEX", "FirstNight", 0m), Token);
        var percentAbove100 = await client.PostJsonAsync("/api/cancellation-policies", Policy("P1", "Percent", 120m), Token);
        var firstNightWithValue = await client.PostJsonAsync("/api/cancellation-policies", Policy("P2", "FirstNight", 10m), Token);
        var nonRefundable = await client.PostJsonAsync("/api/cancellation-policies", Policy("NRF", "Percent", 100m, freeHours: 0), Token);

        Assert.Equal("reservations.cancellation_policy_code_taken", duplicate.Code);
        Assert.Equal(HttpStatusCode.BadRequest, percentAbove100.Status);
        Assert.Equal(HttpStatusCode.BadRequest, firstNightWithValue.Status);
        Assert.Equal(HttpStatusCode.Created, nonRefundable.Status);
        Assert.Equal("Percent", nonRefundable.Body.GetProperty("penaltyType").GetString());
    }

    [Theory]
    [InlineData("REC")]
    [InlineData("HKS")]
    public async Task Roles_without_rates_manage_are_refused(string role)
    {
        var hotel = await database.SeedHotelAsync(await database.CreateTenantAsync(Token), Token);
        using var client = await database.SignInAsync(hotel.Tenant, role, Token);

        var response = await client.GetJsonAsync("/api/rate-plans", Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.Status);
    }

    internal static object Money(string amount, string currency = "EUR") => new { amount, currency };

    private static object Policy(string code, string penaltyType, decimal penaltyValue, int freeHours = 48) =>
        new { code, name = $"Policy {code}", freeUntilHoursBeforeArrival = freeHours, penaltyType, penaltyValue };

    private static object Plan(string code, Guid policy, decimal? percentOff) =>
        new { code, name = $"Plan {code}", mealPlan = "RoomOnly", cancellationPolicyId = policy, percentOff };

    private static async Task<Guid> CreatePolicyAsync(HttpClient client)
    {
        var response = await client.PostJsonAsync("/api/cancellation-policies", Policy("FLEX", "FirstNight", 0m), Token);
        Assert.True(response.Status == HttpStatusCode.Created, response.ToString());
        return response.Body.GetProperty("id").GetGuid();
    }

    private static async Task<(Guid Bar, Guid Nrf)> CreatePlansAsync(HttpClient client, decimal percentOff = 15m)
    {
        var policy = await CreatePolicyAsync(client);
        var bar = await client.PostJsonAsync("/api/rate-plans", Plan("BAR", policy, null), Token);
        var nrf = await client.PostJsonAsync("/api/rate-plans", Plan("NRF", policy, percentOff), Token);
        return (bar.Body.GetProperty("id").GetGuid(), nrf.Body.GetProperty("id").GetGuid());
    }
}
