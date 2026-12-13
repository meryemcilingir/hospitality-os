using System.Net;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.PropertySetup.Tests;

/// <summary>Floors, room types and rooms through HTTP: CRUD, uniqueness, referential guards and their events.</summary>
public sealed class RoomStructureTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rooms_are_created_listed_and_carry_floor_and_type()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = await database.SignInAsync(tenant, "GM", Token);
        var floor = await SetupApi.CreateFloorAsync(client, 1, Token);
        var type = await SetupApi.CreateRoomTypeAsync(client, "dbl", Token);
        await SetupApi.CreateRoomAsync(client, "102", floor, type, Token);
        await SetupApi.CreateRoomAsync(client, "101", floor, type, Token);

        var rooms = await client.GetJsonAsync("/api/rooms", Token);
        var types = await client.GetJsonAsync("/api/room-types", Token);
        var floors = await client.GetJsonAsync("/api/floors", Token);

        Assert.Equal(["101", "102"], rooms.Body.EnumerateArray().Select(room => room.GetProperty("number").GetString()));
        Assert.All(rooms.Body.EnumerateArray(), room => Assert.Equal("DBL", room.GetProperty("roomTypeCode").GetString()));
        Assert.Equal(2, types.Body[0].GetProperty("activeRoomCount").GetInt32());
        Assert.Equal(2, floors.Body[0].GetProperty("roomCount").GetInt32());
    }

    [Fact]
    public async Task Duplicate_numbers_and_codes_are_conflicts()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = await database.SignInAsync(tenant, "GM", Token);
        var floor = await SetupApi.CreateFloorAsync(client, 1, Token);
        var type = await SetupApi.CreateRoomTypeAsync(client, "DBL", Token);
        await SetupApi.CreateRoomAsync(client, "101", floor, type, Token);

        var floorAgain = await client.PostJsonAsync("/api/floors", new { number = 1, name = "Again" }, Token);
        var typeAgain = await client.PostJsonAsync("/api/room-types", SetupApi.RoomType("dbl"), Token);
        var roomAgain = await client.PostJsonAsync("/api/rooms", new { number = "101", floorId = floor, roomTypeId = type }, Token);

        Assert.Equal("property.floor_number_taken", floorAgain.Code);
        Assert.Equal("property.room_type_code_taken", typeAgain.Code);
        Assert.Equal("property.room_number_taken", roomAgain.Code);
        Assert.All([floorAgain, typeAgain, roomAgain], response => Assert.Equal(HttpStatusCode.Conflict, response.Status));
    }

    [Fact]
    public async Task Room_type_occupancy_must_satisfy_base_not_above_max()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = await database.SignInAsync(tenant, "GM", Token);

        var response = await client.PostJsonAsync("/api/room-types", SetupApi.RoomType("TWN", baseOccupancy: 3, maxOccupancy: 2), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.True(response.Body.GetProperty("errors").TryGetProperty("maxOccupancy", out _), response.ToString());
    }

    [Fact]
    public async Task Floors_and_room_types_in_use_cannot_be_deleted_but_unused_ones_can()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = await database.SignInAsync(tenant, "GM", Token);
        var floor = await SetupApi.CreateFloorAsync(client, 1, Token);
        var emptyFloor = await SetupApi.CreateFloorAsync(client, 2, Token);
        var type = await SetupApi.CreateRoomTypeAsync(client, "DBL", Token);
        var unusedType = await SetupApi.CreateRoomTypeAsync(client, "STE", Token);
        var room = await SetupApi.CreateRoomAsync(client, "101", floor, type, Token);
        await client.DeleteJsonAsync($"/api/rooms/{room}", Token);

        var floorInUse = await client.DeleteJsonAsync($"/api/floors/{floor}", Token);
        var typeInUse = await client.DeleteJsonAsync($"/api/room-types/{type}", Token);
        var floorDeleted = await client.DeleteJsonAsync($"/api/floors/{emptyFloor}", Token);
        var typeDeleted = await client.DeleteJsonAsync($"/api/room-types/{unusedType}", Token);

        // Even an inactive room keeps its floor and type (rooms are never deleted).
        Assert.Equal("property.floor_has_rooms", floorInUse.Code);
        Assert.Equal("property.room_type_has_rooms", typeInUse.Code);
        Assert.Equal(HttpStatusCode.NoContent, floorDeleted.Status);
        Assert.Equal(HttpStatusCode.NoContent, typeDeleted.Status);
    }

    [Fact]
    public async Task Deactivated_rooms_leave_the_list_and_the_active_count_and_can_return()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = await database.SignInAsync(tenant, "GM", Token);
        var floor = await SetupApi.CreateFloorAsync(client, 1, Token);
        var type = await SetupApi.CreateRoomTypeAsync(client, "DBL", Token);
        var room = await SetupApi.CreateRoomAsync(client, "101", floor, type, Token);

        await client.DeleteJsonAsync($"/api/rooms/{room}", Token);
        var active = await client.GetJsonAsync("/api/rooms", Token);
        var all = await client.GetJsonAsync("/api/rooms?includeInactive=true", Token);
        var reactivated = await client.PutJsonAsync($"/api/rooms/{room}", new { number = "101", floorId = floor, roomTypeId = type, isActive = true }, Token);

        Assert.Empty(active.Body.EnumerateArray());
        Assert.False(all.Body[0].GetProperty("isActive").GetBoolean());
        Assert.True(reactivated.Body.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task A_room_cannot_use_a_floor_of_another_property_of_the_same_tenant()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var secondProperty = await database.CreatePropertyAsync(tenant.TenantId, Token);
        using var first = await database.SignInAsync(tenant, "GM", Token);
        using var second = await database.SignInAsync(tenant with { PropertyId = secondProperty }, "GM", Token);
        var foreignFloor = await SetupApi.CreateFloorAsync(second, 1, Token);
        var type = await SetupApi.CreateRoomTypeAsync(first, "DBL", Token);

        var response = await first.PostJsonAsync("/api/rooms", new { number = "101", floorId = foreignFloor, roomTypeId = type }, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.Status);
        Assert.Equal("property.floor_not_found", response.Code);
    }

    [Fact]
    public async Task Room_and_room_type_changes_are_published_to_the_outbox()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = await database.SignInAsync(tenant, "GM", Token);
        var floor = await SetupApi.CreateFloorAsync(client, 1, Token);
        var single = await SetupApi.CreateRoomTypeAsync(client, "SGL", Token);
        var dbl = await SetupApi.CreateRoomTypeAsync(client, "DBL", Token);
        var room = await SetupApi.CreateRoomAsync(client, "101", floor, single, Token);
        await client.PutJsonAsync($"/api/rooms/{room}", new { number = "101", floorId = floor, roomTypeId = dbl, isActive = true }, Token);
        await client.DeleteJsonAsync($"/api/rooms/{room}", Token);
        await client.PutJsonAsync($"/api/floors/{floor}", new { number = 5, name = "Fifth" }, Token);

        var typeEvents = await database.EventsAsync("property", "property.room-type-changed", tenant.TenantId, Token);
        var roomEvents = await database.EventsAsync("property", "property.room-changed", tenant.TenantId, Token);

        Assert.Equal(["SGL", "DBL"], typeEvents.Select(item => item.GetProperty("code").GetString()));
        Assert.Equal(4, roomEvents.Count);
        Assert.Equal(single, roomEvents[1].GetProperty("previousRoomTypeId").GetGuid());
        Assert.Equal(dbl, roomEvents[1].GetProperty("roomTypeId").GetGuid());
        Assert.False(roomEvents[2].GetProperty("isActive").GetBoolean());
        Assert.Equal(5, roomEvents[3].GetProperty("floor").GetInt32());
    }
}
