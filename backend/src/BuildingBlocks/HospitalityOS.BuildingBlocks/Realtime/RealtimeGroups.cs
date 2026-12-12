using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.BuildingBlocks.Realtime;

/// <summary>
/// SignalR group names (realtime.md §3). Built on the server only — from token claims when a connection joins, from the
/// tenant context when a message is sent (T3). Department and stay groups follow with Housekeeping/Maintenance and the
/// guest hub.
/// </summary>
public static class RealtimeGroups
{
    public static string Property(TenantId tenantId, PropertyId propertyId) => $"t:{tenantId}:p:{propertyId}";

    public static string Board(TenantId tenantId, PropertyId propertyId) => $"{Property(tenantId, propertyId)}:board";

    public static string User(TenantId tenantId, PropertyId propertyId, UserId userId) => $"{Property(tenantId, propertyId)}:u:{userId}";
}
