using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Insights.Domain;
using HospitalityOS.Modules.Insights.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Insights.Features.Timeline;

/// <remarks>
/// <c>resetRequired</c>: the catch-up after <c>afterSequence</c> is longer than <c>limit</c> or reaches back past the
/// retained entries — the client replaces its list with <c>entries</c> (the latest page) instead of appending (realtime.md §5).
/// </remarks>
internal sealed record TimelineResponse(IReadOnlyList<TimelineEntryResponse> Entries, long LatestSequence, bool ResetRequired);

/// <summary>
/// The Ops Timeline of the selected property, oldest first: without <c>afterSequence</c> the latest <c>limit</c> entries;
/// with it the entries after that number (incremental catch-up, realtime.md §5).
/// </summary>
internal sealed record GetTimeline(long? AfterSequence, int? Limit) : IQuery<Result<TimelineResponse>>;

internal sealed class GetTimelineHandler(InsightsDbContext db, ITenantContext tenant) : IQueryHandler<GetTimeline, Result<TimelineResponse>>
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 200;

    public async Task<Result<TimelineResponse>> HandleAsync(GetTimeline request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var limit = Math.Clamp(request.Limit ?? DefaultLimit, 1, MaxLimit);
        var entries = db.Timeline.AsNoTracking().Where(entry => entry.PropertyId == propertyId);
        // Read before the page: an entry committed in between then shows up in the page, and LatestSequence takes the
        // page's last number — never a number whose entry the client did not receive.
        var latest = await entries.MaxAsync(entry => (long?)entry.Sequence, cancellationToken) ?? 0;
        if (request.AfterSequence is { } after)
        {
            var oldest = await entries.MinAsync(entry => (long?)entry.Sequence, cancellationToken) ?? after + 1;
            var page = await entries.Where(entry => entry.Sequence > after).OrderBy(entry => entry.Sequence).Take(limit + 1).ToListAsync(cancellationToken);
            if (page.Count <= limit && after + 1 >= oldest)
            {
                return Respond([.. page.Select(TimelineEntryResponse.From)], latest, resetRequired: false);
            }

            return Respond(await LatestAsync(entries, limit, cancellationToken), latest, resetRequired: true);
        }

        return Respond(await LatestAsync(entries, limit, cancellationToken), latest, resetRequired: false);
    }

    private static TimelineResponse Respond(IReadOnlyList<TimelineEntryResponse> entries, long latest, bool resetRequired) =>
        new(entries, Math.Max(latest, entries.Count == 0 ? 0 : entries[^1].Sequence), resetRequired);

    private static async Task<IReadOnlyList<TimelineEntryResponse>> LatestAsync(IQueryable<TimelineEntry> entries, int limit, CancellationToken cancellationToken) =>
        [.. (await entries.OrderByDescending(entry => entry.Sequence).Take(limit).ToListAsync(cancellationToken)).OrderBy(entry => entry.Sequence).Select(TimelineEntryResponse.From)];
}

/// <summary>
/// The daily retention job (entities.md: 90 days): deletes the property's entries older than
/// <see cref="TimelineEntry.RetentionDays"/>. Dispatched by the scheduled property job in the property's tenant context.
/// </summary>
internal sealed record PruneTimeline : ICommand<Result>;

internal sealed class PruneTimelineHandler(InsightsDbContext db, ITenantContext tenant, IClock clock) : ICommandHandler<PruneTimeline, Result>
{
    public async Task<Result> HandleAsync(PruneTimeline request, CancellationToken cancellationToken)
    {
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var cutoff = clock.UtcNow.AddDays(-TimelineEntry.RetentionDays);
        await db.Timeline.Where(entry => entry.PropertyId == propertyId && entry.OccurredAt < cutoff).ExecuteDeleteAsync(cancellationToken);
        return Result.Success();
    }
}

internal static class TimelineEndpoints
{
    /// <summary><c>GET /api/insights/timeline?afterSequence=&amp;limit=</c> (timeline.view).</summary>
    public static void Map(IEndpointRouteBuilder insights) =>
        insights.MapGet(
                "/timeline",
                async (long? afterSequence, int? limit, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new GetTimeline(afterSequence, limit), cancellationToken)).ToHttpResult())
            .WithName("GetTimeline")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.Timeline.View);
}
