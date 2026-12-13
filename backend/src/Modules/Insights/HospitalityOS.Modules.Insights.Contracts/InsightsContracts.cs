namespace HospitalityOS.Modules.Insights.Contracts;

/// <summary>
/// Names shared with clients: the realtime message types of the Insights read models (realtime.md §4). Insights is
/// event-fed and read-only (modules.md §1), so it has no synchronous API and publishes no integration events.
/// </summary>
public static class InsightsMessageTypes
{
    /// <summary>One or more rooms of the Live Room Board changed; <c>data.rooms</c> holds their new entries.</summary>
    public const string RoomBoardChanged = "insights.room-board-changed";

    /// <summary>A new Ops Timeline entry (property group, <c>timeline.view</c>); <c>sequence</c> is the timeline's own.</summary>
    public const string TimelineEntryAdded = "insights.timeline-entry-added";
}
