using System.ComponentModel.DataAnnotations;

namespace HospitalityOS.Modules.Platform.Features.DemoSandboxes;

/// <summary>
/// Demo mode (section <c>Demo</c>, ADR-0006/0007, rule T6). Off by default: the demo endpoints are only mapped and the
/// clean-up only runs when <see cref="Enabled"/> is true (Development and the hosted demo). The per-IP limit of new
/// sandboxes is <c>RateLimiting:DemoSandboxesPerHour</c>.
/// </summary>
internal sealed class DemoOptions
{
    public const string SectionName = "Demo";

    public bool Enabled { get; set; }

    /// <summary>How long a sandbox lives (ADR-0006: 3 h).</summary>
    public TimeSpan SandboxLifetime { get; set; } = TimeSpan.FromHours(3);

    /// <summary>Active sandboxes at most; creating one more deletes the oldest.</summary>
    [Range(1, 10_000)]
    public int MaxActiveSandboxes { get; set; } = 50;

    /// <summary>How often expired sandboxes are deleted.</summary>
    public TimeSpan CleanupInterval { get; set; } = TimeSpan.FromMinutes(5);
}
