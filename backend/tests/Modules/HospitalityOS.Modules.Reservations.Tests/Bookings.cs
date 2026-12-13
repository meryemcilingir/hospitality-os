using System.Globalization;
using System.Net;
using System.Text.Json;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.Reservations.Tests;

/// <summary>A seeded hotel with inventory and rates and a receptionist's client, for booking tests.</summary>
internal sealed record BookingHotel(PostgresFixture Database, HttpClient Client, SeededHotel Hotel, SeededRates Rates, DateOnly Today)
{
    public Guid Type(string code) => Hotel.Type(code).Id;

    public async Task<JsonElement> BookAsync(DateOnly arrival, int nights, string type = "DBL", Guid? plan = null, CancellationToken cancellationToken = default)
    {
        var response = await Client.PostJsonAsync("/api/reservations", Bookings.Body(this, arrival, nights, type, plan), cancellationToken, Bookings.Key());
        Assert.True(response.Status == HttpStatusCode.Created, response.ToString());
        return response.Body;
    }

    /// <summary>Sold rooms of a room type per night, comma separated.</summary>
    public async Task<string> SoldAsync(string type, CancellationToken cancellationToken, params DateOnly[] nights)
    {
        var sold = new List<int>();
        foreach (var night in nights)
        {
            sold.Add(await SqlHelpers.ScalarAsync<int>(
                Database.SuperuserConnectionString,
                "SELECT sold FROM reservations.room_type_inventory WHERE room_type_id = @type AND date = @date",
                cancellationToken,
                ("type", Type(type)),
                ("date", night)));
        }

        return string.Join(',', sold);
    }
}

internal static class Bookings
{
    public static async Task<BookingHotel> HotelAsync(PostgresFixture database, CancellationToken cancellationToken, string role = "REC", params (string Code, int MaxOccupancy, int Rooms)[] roomTypes)
    {
        var hotel = await database.SeedHotelAsync(await database.CreateTenantAsync(cancellationToken), cancellationToken, roomTypes: roomTypes.Length == 0 ? [("DBL", 2, 3), ("STE", 3, 2)] : roomTypes);
        var today = RateSeed.LocalToday();
        await database.SeedInventoryAsync(hotel, today.AddDays(-2), today.AddDays(90), cancellationToken);
        var rates = await database.SeedRatesAsync(hotel, today.AddDays(-2), today.AddDays(60), cancellationToken);
        return new BookingHotel(database, await database.SignInAsync(hotel.Tenant, role, cancellationToken), hotel, rates, today);
    }

    public static object Body(BookingHotel booking, DateOnly arrival, int nights, string type = "DBL", Guid? plan = null) => new
    {
        arrival,
        departure = arrival.AddDays(nights),
        source = "Phone",
        booker = new { firstName = "Ada", lastName = "Lovelace", email = "ada@example.test", language = "en", vipLevel = 0 },
        lines = new[] { new { roomTypeId = booking.Type(type), ratePlanId = plan ?? booking.Rates.BasePlanId, adults = 2, children = 0 } },
    };

    public static string Key() => Guid.NewGuid().ToString("N");

    public static string Amount(JsonElement money) => money.GetProperty("amount").GetString()!;

    public static string Nights(JsonElement line) =>
        string.Join(',', line.GetProperty("nights").EnumerateArray().Select(night => Amount(night.GetProperty("amount"))));

    public static string Iso(DateOnly date) => date.ToString("O", CultureInfo.InvariantCulture);
}
