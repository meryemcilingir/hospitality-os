using System.ComponentModel.DataAnnotations;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Messaging;

/// <summary>Outbox processor settings (section <c>Messaging:Outbox</c>, messaging-and-consistency.md §3).</summary>
public sealed class OutboxOptions
{
    public const string SectionName = "Messaging:Outbox";

    /// <summary>Runs the background processor. Tests switch it off and drive batches themselves.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Fallback polling interval; <c>LISTEN/NOTIFY</c> wakes the processor right after a commit.</summary>
    [Range(typeof(TimeSpan), "00:00:00.100", "00:10:00")]
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(5);

    [Range(1, 1000)]
    public int BatchSize { get; set; } = 100;

    /// <summary>After this many failed attempts a message becomes <c>Failed</c> (rule E3).</summary>
    [Range(1, 100)]
    public int MaxAttempts { get; set; } = 10;

    /// <summary>A claimed message is reclaimable after this time (the processor that claimed it is presumed dead).</summary>
    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan LeaseDuration { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>Backoff: <c>min(BaseBackoff × 2^(attempt − 1), MaxBackoff)</c> plus up to 20 % jitter.</summary>
    [Range(typeof(TimeSpan), "00:00:00.010", "00:10:00")]
    public TimeSpan BaseBackoff { get; set; } = TimeSpan.FromSeconds(1);

    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan MaxBackoff { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Readiness reports Degraded when a due message waits longer than this.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan MaxLag { get; set; } = TimeSpan.FromMinutes(1);
}
