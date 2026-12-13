using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.Insights.Domain;

/// <summary>
/// One Ops Timeline entry (entities.md: TimelineEntry) for an integration event marked TL in domain-events.md. The summary is
/// an i18n key plus arguments — the EN/TR texts belong to the client (Transloco). <c>Sequence</c> is the timeline's own
/// monotonic number per property (realtime.md §4), allocated in commit order. Kept 90 days.
/// </summary>
internal sealed class TimelineEntry
{
    public const int RetentionDays = 90;

    public TenantId TenantId { get; set; }

    public PropertyId PropertyId { get; set; }

    public long Sequence { get; set; }

    public Guid EventId { get; set; }

    public string Type { get; set; } = string.Empty;

    public string Module { get; set; } = string.Empty;

    public string SummaryKey { get; set; } = string.Empty;

    /// <summary>JSON object of string arguments for the summary.</summary>
    public string SummaryArgs { get; set; } = "{}";

    public string ActorType { get; set; } = string.Empty;

    public Guid? ActorId { get; set; }

    public Guid? RoomId { get; set; }

    public string? RoomNumber { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    public string? CorrelationId { get; set; }

    /// <summary>The event's data as published (no personal data by contract).</summary>
    public string Payload { get; set; } = "{}";
}

/// <summary>The timeline's sequence per property.</summary>
internal sealed class TimelineSequence
{
    public TenantId TenantId { get; set; }

    public PropertyId PropertyId { get; set; }

    public long Value { get; set; }
}
