using System.ComponentModel.DataAnnotations;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Scheduling;

/// <summary>Settings of the scheduled per-property commands (section <c>Scheduling</c>, task 1.3).</summary>
public sealed class PropertyJobOptions
{
    public const string SectionName = "Scheduling";

    /// <summary>Runs the background service. Tests switch it off and call <see cref="PropertyJobRunner"/> themselves.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Time between runs; the first run starts right after the API starts.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "7.00:00:00")]
    public TimeSpan Interval { get; set; } = TimeSpan.FromDays(1);
}
