using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.Platform.Contracts;

/// <summary>
/// The frozen demo templates the sandboxes are cloned from (task 2.9, ADR-0018). Only the Development seed process
/// (<c>seed-demo</c>) creates them (the hosted demo loads an exported snapshot of them, <see cref="ImportAsync"/>): right after a demo hotel was seeded, its tenant is copied once into a template tenant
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

    /// <summary>
    /// Writes every registered template — its frozen rows, template day and time zone — as a gzip-compressed JSON
    /// snapshot (the file the hosted demo loads, task 2.15). The rows are the template's staged row-type texts, so the
    /// snapshot fits exactly the schema it was made with (its catalog signature).
    /// </summary>
    Task ExportAsync(Stream destination, CancellationToken cancellationToken);

    /// <summary>
    /// Loads the templates of a snapshot written by <see cref="ExportAsync"/> that are not registered yet: their rows
    /// are staged, the template tenant is written from them (ids and dates unchanged) and registered with its template
    /// day. Templates that exist are left alone, so loading twice is a no-op. Returns the keys loaded.
    /// </summary>
    /// <exception cref="InvalidOperationException">The snapshot was made for another schema (catalog signature).</exception>
    Task<IReadOnlyList<string>> ImportAsync(Stream source, CancellationToken cancellationToken);
}

/// <summary>A template that was just frozen.</summary>
public sealed record DemoTemplateSnapshot(TenantId TemplateTenantId, DateOnly TemplateDay, long Rows, TimeSpan Elapsed);
