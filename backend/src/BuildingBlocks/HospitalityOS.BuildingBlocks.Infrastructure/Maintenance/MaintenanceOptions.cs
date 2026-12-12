using System.ComponentModel.DataAnnotations;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Maintenance;

/// <summary>Scheduled maintenance settings (section <c>Maintenance</c>, task 0.11b, ADR-0014).</summary>
public sealed class MaintenanceOptions
{
    public const string SectionName = "Maintenance";

    /// <summary>Runs the background service. Tests switch it off and run <see cref="MaintenanceTasks"/> themselves.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Time between runs; the first run starts right after the API starts.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(1);

    /// <summary>Audit partitions exist for the current month and at least this many following months.</summary>
    [Range(3, 24)]
    public int AuditMonthsAhead { get; set; } = 3;

    /// <summary>Processed outbox rows are deleted this long after processing (messaging-and-consistency.md §3).</summary>
    [Range(typeof(TimeSpan), "01:00:00", "90.00:00:00")]
    public TimeSpan ProcessedOutboxRetention { get; set; } = TimeSpan.FromDays(7);
}
