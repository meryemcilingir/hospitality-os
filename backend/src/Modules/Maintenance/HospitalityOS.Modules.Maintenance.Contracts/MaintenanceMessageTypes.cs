namespace HospitalityOS.Modules.Maintenance.Contracts;

/// <summary>Realtime message types sent by Maintenance (realtime.md §4). Hints only: clients reload through the API.</summary>
public static class MaintenanceMessageTypes
{
    /// <summary>To the maintenance department group: a work order or an out-of-order/out-of-service period changed.</summary>
    public const string WorkOrdersChanged = "maintenance.work-orders-changed";
}
