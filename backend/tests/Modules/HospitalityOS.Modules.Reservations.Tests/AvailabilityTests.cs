using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.Reservations.Tests;

/// <summary>Task 1.4: availability search — R1 (minimum over the nights), R2 (departure night not consumed), R9, prices, speed.</summary>
public sealed class AvailabilityTests(PostgresFixture database)
{
    private readonly Dictionary<Guid, SeededRates> _rates = [];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Search_returns_rooms_left_and_total_price_per_rate_plan()
    {
        var (client, hotel, today) = await HotelAsync();
        var arrival = today.AddDays(5);
        await database.SetSoldAsync(hotel.Type("DBL").Id, arrival.AddDays(1), 2, Token);

        var result = await SearchAsync(client, arrival, arrival.AddDays(3), adults: 2);

        var dbl = Type(result, "DBL");
        Assert.Equal(3, result.Body.GetProperty("nights").GetInt32());
        Assert.Equal("EUR", result.Body.GetProperty("currency").GetString());
        Assert.Equal(1, dbl.GetProperty("available").GetInt32()); // R1: 3 rooms, 2 sold on the second night → 1 for the whole stay
        Assert.Equal(["BAR", "NRF"], dbl.GetProperty("ratePlans").EnumerateArray().Select(plan => plan.GetProperty("code").GetString()));
        Assert.Equal("300.0000", Plan(dbl, "BAR").GetProperty("total").GetProperty("amount").GetString());
        Assert.Equal("255.0000", Plan(dbl, "NRF").GetProperty("total").GetProperty("amount").GetString()); // 3 × 85
        Assert.Equal(3, Plan(dbl, "BAR").GetProperty("nightly").GetArrayLength());
        Assert.Equal("FLEX", Plan(dbl, "BAR").GetProperty("cancellationPolicy").GetProperty("code").GetString());
    }

    [Fact]
    public async Task R2_the_departure_night_is_not_consumed_but_the_arrival_night_is()
    {
        var (client, hotel, today) = await HotelAsync();
        var arrival = today.AddDays(10);
        var departure = arrival.AddDays(2);
        await database.SetSoldAsync(hotel.Type("DBL").Id, departure, 3, Token);
        await database.SetSoldAsync(hotel.Type("STE").Id, arrival, 1, Token);

        var result = await SearchAsync(client, arrival, departure, adults: 2);

        Assert.Equal(3, Type(result, "DBL").GetProperty("available").GetInt32());
        Assert.Equal(0, Type(result, "STE").GetProperty("available").GetInt32());
    }

    [Fact]
    public async Task R1_sold_out_types_stay_listed_with_zero_and_reality_conflicts_never_show_negative()
    {
        var (client, hotel, today) = await HotelAsync();
        var arrival = today.AddDays(3);
        await database.SetSoldAsync(hotel.Type("DBL").Id, arrival, 4, Token); // conflict: 4 sold of 3 rooms (M1)

        var result = await SearchAsync(client, arrival, arrival.AddDays(1), adults: 1);

        Assert.Equal(0, Type(result, "DBL").GetProperty("available").GetInt32());
        Assert.Equal(1, Type(result, "STE").GetProperty("available").GetInt32());
    }

    [Fact]
    public async Task R9_room_types_too_small_for_the_party_are_not_offered()
    {
        var (client, _, today) = await HotelAsync();

        var result = await SearchAsync(client, today.AddDays(1), today.AddDays(2), adults: 2, children: 1);

        Assert.Equal(["STE"], result.Body.GetProperty("roomTypes").EnumerateArray().Select(type => type.GetProperty("code").GetString()));
    }

    [Fact]
    public async Task Plans_without_a_price_for_every_night_and_inactive_plans_are_not_offered()
    {
        var (client, hotel, today) = await HotelAsync();
        var lastPricedNight = today.AddDays(60);

        var beyondPrices = await SearchAsync(client, lastPricedNight, lastPricedNight.AddDays(2), adults: 1);
        await InventoryApi.ExecuteAsync(database, "UPDATE reservations.rate_plans SET is_active = false WHERE id = @id", Token, ("id", _rates[hotel.Tenant.TenantId.Value].BasePlanId));
        var baseInactive = await SearchAsync(client, today.AddDays(1), today.AddDays(2), adults: 1);

        Assert.Empty(Type(beyondPrices, "DBL").GetProperty("ratePlans").EnumerateArray());
        Assert.Empty(Type(baseInactive, "DBL").GetProperty("ratePlans").EnumerateArray()); // derived plans follow their base
    }

    [Theory]
    [InlineData(0, 0, HttpStatusCode.BadRequest)]   // departure = arrival (R2)
    [InlineData(-1, 1, HttpStatusCode.UnprocessableEntity)] // arrival in the past
    public async Task Invalid_stays_are_refused(int arrivalOffset, int nights, HttpStatusCode expected)
    {
        var (client, _, today) = await HotelAsync();
        var arrival = today.AddDays(arrivalOffset);

        var result = await SearchAsync(client, arrival, arrival.AddDays(nights), adults: 1);

        Assert.Equal(expected, result.Status);
    }

    [Fact]
    public async Task Search_p95_is_below_300_ms_on_the_template_hotel()
    {
        await database.LoadDevSeedAsync(Token);
        using var client = await database.SignInSeedUserAsync(DevSeed.ReceptionistEmail, DevSeed.BoutiqueHotel, Token);
        var today = RateSeed.LocalToday();
        var random = new Random(20261213);
        for (var i = 0; i < 5; i++)
        {
            await SearchAsync(client, today.AddDays(i), today.AddDays(i + 2), adults: 2); // warm-up
        }

        var timings = new List<double>();
        for (var i = 0; i < 100; i++)
        {
            var arrival = today.AddDays(random.Next(0, 365));
            var watch = Stopwatch.StartNew();
            var result = await SearchAsync(client, arrival, arrival.AddDays(random.Next(1, 15)), adults: random.Next(1, 3));
            timings.Add(watch.Elapsed.TotalMilliseconds);
            Assert.Equal(HttpStatusCode.OK, result.Status);
        }

        timings.Sort();
        var p95 = timings[(int)Math.Ceiling(timings.Count * 0.95) - 1];
        TestContext.Current.TestOutputHelper?.WriteLine($"Availability search on 42 rooms / 730 days: p50 {timings[49]:F1} ms, p95 {p95:F1} ms");
        Assert.True(p95 < 300, $"p95 {p95:F1} ms");
    }

    private async Task<(HttpClient Client, SeededHotel Hotel, DateOnly Today)> HotelAsync()
    {
        var hotel = await database.SeedHotelAsync(await database.CreateTenantAsync(Token), Token, roomTypes: [("DBL", 2, 3), ("STE", 3, 1)]);
        var today = RateSeed.LocalToday();
        await database.SeedInventoryAsync(hotel, today.AddDays(-2), today.AddDays(90), Token);
        _rates[hotel.Tenant.TenantId.Value] = await database.SeedRatesAsync(hotel, today.AddDays(-2), today.AddDays(60), Token);
        return (await database.SignInAsync(hotel.Tenant, "REC", Token), hotel, today);
    }

    private static Task<ApiResponse> SearchAsync(HttpClient client, DateOnly arrival, DateOnly departure, int adults, int children = 0) =>
        client.GetJsonAsync(
            string.Create(CultureInfo.InvariantCulture, $"/api/availability?arrival={arrival:O}&departure={departure:O}&adults={adults}&children={children}"),
            Token);

    private static JsonElement Type(ApiResponse result, string code) =>
        result.Body.GetProperty("roomTypes").EnumerateArray().Single(type => type.GetProperty("code").GetString() == code);

    private static JsonElement Plan(JsonElement type, string code) =>
        type.GetProperty("ratePlans").EnumerateArray().Single(plan => plan.GetProperty("code").GetString() == code);
}
