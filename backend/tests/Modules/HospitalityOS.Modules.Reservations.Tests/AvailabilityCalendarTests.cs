using System.Net;
using HospitalityOS.IntegrationTests;
using static HospitalityOS.Modules.Reservations.Tests.Bookings;

namespace HospitalityOS.Modules.Reservations.Tests;

/// <summary>Availability calendar (task 1.13): every inventory night carries the base plan's price of the room type.</summary>
public sealed class AvailabilityCalendarTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Inventory_nights_carry_the_base_rate_and_none_where_no_price_is_set()
    {
        var booking = await HotelAsync(database, Token);
        var priced = booking.Today.AddDays(60); // last seeded price
        var unpriced = booking.Today.AddDays(61);

        var response = await booking.Client.GetJsonAsync($"/api/room-type-inventory?from={Iso(priced)}&to={Iso(unpriced)}", Token);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        var nights = response.Body.GetProperty("roomTypes")[0].GetProperty("nights");
        Assert.Equal("100.0000", Amount(nights[0].GetProperty("baseRate")));
        Assert.Equal("EUR", nights[0].GetProperty("baseRate").GetProperty("currency").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, nights[1].GetProperty("baseRate").ValueKind);
    }
}
