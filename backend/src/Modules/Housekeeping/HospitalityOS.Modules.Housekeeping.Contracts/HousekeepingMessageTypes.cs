namespace HospitalityOS.Modules.Housekeeping.Contracts;

/// <summary>Realtime message types sent by Housekeeping (realtime.md §4). Hints only: clients reload through the API.</summary>
public static class HousekeepingMessageTypes
{
    /// <summary>To the housekeeping department group: a task was created, assigned, started, completed or inspected.</summary>
    public const string TasksChanged = "housekeeping.tasks-changed";
}
