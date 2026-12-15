using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.Platform.Contracts;

/// <summary>
/// The frozen demo templates the sandboxes are cloned from (task 2.9, ADR-0018). Only the Development seed process
/// (<c>seed-demo</c>) creates them: right after a demo hotel was seeded, its tenant is copied once into a template tenant
/// that nothing ever changes, so every sandbox shows the seed day's exact picture with its dates moved to today.
/// </summary>
public interface IDemoTemplates
{
    /// <summary>Whether the template <paramref name="key"/> exists.</summary>
    Task<bool> ExistsAsync(string key, CancellationToken cancellationToken);

    /// <summary>
    /// Copies <paramref name="source"/> (dates unchanged) into a new template tenant registered as <paramref name="key"/>,
    /// with today's date in <paramref name="timeZoneId"/> as its template day. Returns <see langword="null"/> when the
    /// template already exists.
    /// </summary>
    Task<DemoTemplateSnapshot?> SnapshotAsync(string key, TenantId source, string timeZoneId, CancellationToken cancellationToken);
}

/// <summary>A template that was just frozen.</summary>
public sealed record DemoTemplateSnapshot(TenantId TemplateTenantId, DateOnly TemplateDay, long Rows, TimeSpan Elapsed);
