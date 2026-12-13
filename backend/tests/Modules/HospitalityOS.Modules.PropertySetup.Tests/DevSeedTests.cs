using System.Net;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.PropertySetup.Tests;

/// <summary>
/// The development seed (scripts/seed/dev-seed.sql) against the migrated schema: the template hotel "Aurora Boutique
/// Hotel" has 3 floors, 42 rooms and 5 room types (task 1.1), read through the API as its owner.
/// </summary>
public sealed class DevSeedTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Template_hotel_has_3_floors_42_rooms_and_5_room_types()
    {
        await database.LoadDevSeedAsync(Token);
        await database.LoadDevSeedAsync(Token); // idempotent: a second run inserts nothing and fails on nothing
        using var client = await OwnerAtBoutiqueHotelAsync();

        var floors = await client.GetJsonAsync("/api/floors", Token);
        var types = await client.GetJsonAsync("/api/room-types", Token);
        var rooms = await client.GetJsonAsync("/api/rooms", Token);
        var settings = await client.GetJsonAsync("/api/property-settings", Token);

        Assert.Equal([14, 14, 14], floors.Body.EnumerateArray().Select(floor => floor.GetProperty("roomCount").GetInt32()));
        Assert.Equal(42, rooms.Body.GetArrayLength());
        Assert.Equal(
            ["DLX:10", "FAM:6", "STD:14", "STE:4", "TWN:8"],
            types.Body.EnumerateArray().Select(type => $"{type.GetProperty("code").GetString()}:{type.GetProperty("activeRoomCount").GetInt32()}"));
        Assert.Equal("EUR", settings.Body.GetProperty("currency").GetString());
        Assert.Equal("Europe/Istanbul", settings.Body.GetProperty("timeZoneId").GetString());
    }

    private async Task<HttpClient> OwnerAtBoutiqueHotelAsync()
    {
        var client = database.Api.CreateHttpsClient();
        var login = await client.PostJsonAsync("/api/sessions", new { email = DevSeed.OwnerEmail, password = DevSeed.Password }, Token);
        Assert.Equal(HttpStatusCode.OK, login.Status);
        client.WithBearer(login.Body.GetProperty("accessToken").GetString()!);
        var selected = await client.PostJsonAsync(
            "/api/sessions/current/select-property",
            new { tenantId = DevSeed.Tenant.Value, propertyId = DevSeed.BoutiqueHotel.Value },
            Token);
        Assert.Equal(HttpStatusCode.OK, selected.Status);
        return client.WithBearer(selected.Body.GetProperty("accessToken").GetString()!);
    }
}
