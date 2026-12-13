using System.Net;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.PropertySetup.Tests;

/// <summary>Request bodies and small helpers for the PropertySetup endpoints.</summary>
internal static class SetupApi
{
    private static readonly string[] _languages = ["tr", "de"];
    private static readonly string[] _amenities = ["Wi-Fi", "Minibar"];
    private static readonly string[] _features = ["Sea view"];

    public static object Settings(string currency = "EUR", string reversalLimit = "250.00", string timeZoneId = "Europe/Istanbul") => new
    {
        timeZoneId,
        currency,
        checkInTime = "14:00:00",
        checkOutTime = "12:00:00",
        defaultLanguage = "en",
        languages = _languages,
        inspectionRequired = true,
        roomChargeAllowed = true,
        reversalLimit,
    };

    public static object RoomType(string code, int baseOccupancy = 2, int maxOccupancy = 2) => new
    {
        code,
        name = $"Room type {code}",
        baseOccupancy,
        maxOccupancy,
        description = (string?)null,
        amenities = _amenities,
    };

    public static async Task<Guid> CreateAsync(HttpClient client, string uri, object body, CancellationToken cancellationToken)
    {
        var response = await client.PostJsonAsync(uri, body, cancellationToken);
        Assert.True(response.Status == HttpStatusCode.Created, response.ToString());
        return response.Body.GetProperty("id").GetGuid();
    }

    public static Task<Guid> CreateFloorAsync(HttpClient client, int number, CancellationToken cancellationToken) =>
        CreateAsync(client, "/api/floors", new { number, name = $"Floor {number}" }, cancellationToken);

    public static Task<Guid> CreateRoomTypeAsync(HttpClient client, string code, CancellationToken cancellationToken) =>
        CreateAsync(client, "/api/room-types", RoomType(code), cancellationToken);

    public static Task<Guid> CreateRoomAsync(HttpClient client, string number, Guid floorId, Guid roomTypeId, CancellationToken cancellationToken) =>
        CreateAsync(client, "/api/rooms", new { number, floorId, roomTypeId, features = _features }, cancellationToken);
}
