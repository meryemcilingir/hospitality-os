using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.PropertySetup.Tests;

/// <summary>
/// The development seed (scripts/seed/dev-seed.sql) against the migrated schema: the template hotel "Aurora Boutique
/// Hotel" has 3 floors, 42 rooms and 5 room types (task 1.1; layout of the design brief), read through the API as its owner.
/// </summary>
public sealed class DevSeedTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Template_hotel_has_3_floors_42_rooms_and_5_room_types()
    {
        await database.LoadDevSeedAsync(Token);
        await database.LoadDevSeedAsync(Token); // idempotent: a second run inserts nothing and fails on nothing
        using var client = await database.SignInSeedUserAsync(DevSeed.OwnerEmail, DevSeed.BoutiqueHotel, Token);

        var floors = await client.GetJsonAsync("/api/floors", Token);
        var types = await client.GetJsonAsync("/api/room-types", Token);
        var rooms = await client.GetJsonAsync("/api/rooms", Token);
        var settings = await client.GetJsonAsync("/api/property-settings", Token);

        Assert.Equal([14, 14, 14], floors.Body.EnumerateArray().Select(floor => floor.GetProperty("roomCount").GetInt32()));
        Assert.Equal(42, rooms.Body.GetArrayLength());
        Assert.Equal(
            ["DLX:10", "FAM:4", "STD:16", "STE:2", "SUP:10"],
            types.Body.EnumerateArray().Select(type => $"{type.GetProperty("code").GetString()}:{type.GetProperty("activeRoomCount").GetInt32()}"));
        Assert.Equal("EUR", settings.Body.GetProperty("currency").GetString());

        // Design brief: 204 is a Deluxe, 207 a Superior.
        var byNumber = rooms.Body.EnumerateArray().ToDictionary(room => room.GetProperty("number").GetString()!, room => room.GetProperty("roomTypeCode").GetString());
        Assert.Equal("DLX", byNumber["204"]);
        Assert.Equal("SUP", byNumber["207"]);
        Assert.Equal("Europe/Istanbul", settings.Body.GetProperty("timeZoneId").GetString());
    }
}
