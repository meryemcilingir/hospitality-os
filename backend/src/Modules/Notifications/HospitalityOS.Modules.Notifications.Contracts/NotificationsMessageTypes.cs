namespace HospitalityOS.Modules.Notifications.Contracts;

/// <summary>Realtime message types sent by Notifications (realtime.md §4). Hints only: clients reload through the API.</summary>
public static class NotificationsMessageTypes
{
    /// <summary>To the recipient's user group: a new notification; <c>data.id</c> is its id.</summary>
    public const string Created = "notifications.created";
}
