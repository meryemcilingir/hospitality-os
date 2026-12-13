using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.Reservations.Tests;

/// <summary>Inventory rows for seeded hotels (the SQL hotel seed publishes no events, so no consumer creates them).</summary>
internal static class InventorySeed
{
    /// <summary>Rows for every room type of the hotel on <c>[from, to]</c>, physical = its seeded rooms.</summary>
    public static async Task SeedInventoryAsync(this PostgresFixture database, SeededHotel hotel, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        foreach (var type in hotel.RoomTypes)
        {
            await InventoryApi.ExecuteAsync(
                database,
                """
                INSERT INTO reservations.room_type_inventory (tenant_id, room_type_id, date, property_id, physical_count, out_of_order, sold, blocked, overbooking_limit)
                SELECT @t, @type, day::date, @p, @rooms, 0, 0, 0, 0 FROM generate_series(@from::date, @to::date, interval '1 day') AS day
                ON CONFLICT DO NOTHING
                """,
                cancellationToken,
                ("t", hotel.Tenant.TenantId.Value),
                ("type", type.Id),
                ("p", hotel.Tenant.PropertyId.Value),
                ("rooms", type.RoomIds.Count),
                ("from", from),
                ("to", to));
        }
    }

    /// <summary>Sets <c>sold</c> of one room type on one night (a booking made elsewhere).</summary>
    public static Task SetSoldAsync(this PostgresFixture database, Guid roomTypeId, DateOnly date, int sold, CancellationToken cancellationToken) =>
        InventoryApi.ExecuteAsync(
            database,
            "UPDATE reservations.room_type_inventory SET sold = @sold WHERE room_type_id = @type AND date = @date",
            cancellationToken,
            ("sold", sold),
            ("type", roomTypeId),
            ("date", date));
}
