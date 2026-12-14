using System.Net;
using HospitalityOS.IntegrationTests;
using static HospitalityOS.Modules.Reservations.Tests.Bookings;

namespace HospitalityOS.Modules.Reservations.Tests;

/// <summary>
/// The front desk's lists (task 1.13 / demo seed): reservations by arrival or departure range and status, and the
/// expected arrival time given at booking.
/// </summary>
public sealed class ListReservationsTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lists_by_arrival_or_departure_range_and_status_with_the_expected_arrival_time()
    {
        var booking = await HotelAsync(database, Token);
        var arrival = booking.Today.AddDays(5);
        var withEta = new Dictionary<string, object?>
        {
            ["arrival"] = arrival,
            ["departure"] = arrival.AddDays(2),
            ["source"] = "Phone",
            ["booker"] = new { firstName = "Amelia", lastName = "Foster", email = (string?)null, language = "en", vipLevel = 0 },
            ["lines"] = new[] { new { roomTypeId = booking.Type("DBL"), ratePlanId = booking.Rates.BasePlanId, adults = 2, children = 0 } },
            ["expectedArrivalTime"] = "15:20",
        };
        var created = await booking.Client.PostJsonAsync("/api/reservations", withEta, Token, Key());
        Assert.Equal(HttpStatusCode.Created, created.Status);
        Assert.Equal("15:20:00", created.Body.GetProperty("expectedArrivalTime").GetString());
        var later = await booking.BookAsync(arrival.AddDays(1), nights: 1, cancellationToken: Token);
        await booking.Client.PostJsonAsync($"/api/reservations/{later.GetProperty("id").GetGuid()}/cancellation", new { }, Token, Key());

        var arriving = await booking.Client.GetJsonAsync($"/api/reservations?arrivalFrom={Iso(arrival)}&arrivalTo={Iso(arrival)}", Token);
        var departing = await booking.Client.GetJsonAsync($"/api/reservations?departureFrom={Iso(arrival.AddDays(2))}&departureTo={Iso(arrival.AddDays(2))}", Token);
        var confirmed = await booking.Client.GetJsonAsync($"/api/reservations?arrivalFrom={Iso(arrival)}&arrivalTo={Iso(arrival.AddDays(1))}&status=Confirmed", Token);

        var amelia = Assert.Single(arriving.Body.EnumerateArray());
        Assert.Equal("Foster", amelia.GetProperty("booker").GetProperty("lastName").GetString());
        Assert.Equal("15:20:00", amelia.GetProperty("expectedArrivalTime").GetString());
        Assert.Equal(2, departing.Body.GetArrayLength()); // Amelia (2 nights) and the cancelled one (1 night) leave the same day
        Assert.Equal(created.Body.GetProperty("id").GetGuid(), Assert.Single(confirmed.Body.EnumerateArray()).GetProperty("id").GetGuid());
    }

    [Theory]
    [InlineData("")]
    [InlineData("?arrivalFrom=2027-01-10")]
    [InlineData("?arrivalFrom=2027-01-10&arrivalTo=2027-01-09")]
    [InlineData("?departureFrom=2027-01-01&departureTo=2027-03-31")]
    public async Task Without_a_valid_range_the_list_is_refused(string query)
    {
        var booking = await HotelAsync(database, Token);

        var response = await booking.Client.GetJsonAsync($"/api/reservations{query}", Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Equal("request.validation_failed", response.Code);
    }
}
