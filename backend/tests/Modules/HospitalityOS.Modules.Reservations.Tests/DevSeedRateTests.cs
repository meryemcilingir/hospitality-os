using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.Reservations.Tests;

/// <summary>The rates of the development seed (task 1.2) through the API: BAR and two derived plans, priced per night.</summary>
public sealed class DevSeedRateTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Template_hotel_has_BAR_and_two_derived_plans_with_prices_for_730_days()
    {
        await database.LoadDevSeedAsync(Token);
        using var client = await database.SignInSeedUserAsync(DevSeed.OwnerEmail, DevSeed.BoutiqueHotel, Token);
        var today = RateSeed.LocalToday();

        var plans = await client.GetJsonAsync("/api/rate-plans", Token);
        var bar = plans.Body.EnumerateArray().Single(plan => plan.GetProperty("code").GetString() == "BAR").GetProperty("id").GetGuid();
        var nrf = plans.Body.EnumerateArray().Single(plan => plan.GetProperty("code").GetString() == "NRF").GetProperty("id").GetGuid();
        var lastDay = await client.GetJsonAsync($"/api/rate-plans/{bar}/daily-rates?from={today.AddDays(729):O}&to={today.AddDays(729):O}", Token);
        var nrfToday = await client.GetJsonAsync($"/api/rate-plans/{nrf}/daily-rates?from={today:O}&to={today:O}", Token);

        Assert.Equal(["BAR", "ADV", "NRF"], plans.Body.EnumerateArray().Select(plan => plan.GetProperty("code").GetString()));
        Assert.All(lastDay.Body.GetProperty("roomTypes").EnumerateArray(), row => Assert.NotEqual(System.Text.Json.JsonValueKind.Null, row.GetProperty("rates")[0].GetProperty("amount").ValueKind));
        var std = nrfToday.Body.GetProperty("roomTypes").EnumerateArray().Single(row => row.GetProperty("code").GetString() == "STD");
        Assert.Equal("93.5000", std.GetProperty("rates")[0].GetProperty("amount").GetProperty("amount").GetString()); // 110 − 15 %
        var barToday = await client.GetJsonAsync($"/api/rate-plans/{bar}/daily-rates?from={today:O}&to={today:O}", Token);
        var dlx = barToday.Body.GetProperty("roomTypes").EnumerateArray().Single(row => row.GetProperty("code").GetString() == "DLX");
        Assert.Equal("142.0000", dlx.GetProperty("rates")[0].GetProperty("amount").GetProperty("amount").GetString()); // design brief
    }

    [Fact]
    public async Task Template_hotel_has_730_nights_of_inventory_counting_its_42_rooms()
    {
        await database.LoadDevSeedAsync(Token);
        using var client = await database.SignInSeedUserAsync(DevSeed.ReceptionistEmail, DevSeed.BoutiqueHotel, Token);
        var today = RateSeed.LocalToday();

        var first = await InventoryApi.NightAsync(client, today, Token);
        var last = await InventoryApi.NightAsync(client, today.AddDays(729), Token);

        Assert.Equal(42, first.Values.Sum(night => night.GetProperty("physical").GetInt32()));
        Assert.Equal(42, last.Values.Sum(night => night.GetProperty("available").GetInt32()));
        Assert.Equal(16, first["STD"].GetProperty("physical").GetInt32());
        Assert.Equal(10, first["SUP"].GetProperty("physical").GetInt32());
        Assert.Equal(2, first["STE"].GetProperty("physical").GetInt32());
    }
}
