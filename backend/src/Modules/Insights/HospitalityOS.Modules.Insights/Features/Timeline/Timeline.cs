using System.Globalization;
using System.Text.Json;
using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Realtime;
using HospitalityOS.Modules.Insights.Contracts;
using HospitalityOS.Modules.Insights.Domain;
using HospitalityOS.Modules.Insights.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Insights.Features.Timeline;

/// <summary>A timeline entry as the API and the realtime hint show it.</summary>
internal sealed record TimelineEntryResponse(
    long Sequence,
    Guid EventId,
    string Type,
    string Module,
    string SummaryKey,
    IReadOnlyDictionary<string, string> SummaryArgs,
    string ActorType,
    Guid? ActorId,
    Guid? RoomId,
    string? RoomNumber,
    DateTimeOffset OccurredAt,
    string? CorrelationId,
    JsonElement Payload)
{
    public static TimelineEntryResponse From(TimelineEntry entry) => new(
        entry.Sequence,
        entry.EventId,
        entry.Type,
        entry.Module,
        entry.SummaryKey,
        JsonSerializer.Deserialize<Dictionary<string, string>>(entry.SummaryArgs) ?? [],
        entry.ActorType,
        entry.ActorId,
        entry.RoomId,
        entry.RoomNumber,
        entry.OccurredAt,
        entry.CorrelationId,
        JsonDocument.Parse(entry.Payload).RootElement.Clone());
}

/// <summary>
/// Writes timeline entries: the next sequence of the property (one row per property, <c>ON CONFLICT … RETURNING</c>; its
/// row lock holds until the commit, so numbers are handed out in commit order and catch-up never skips a late commit),
/// the room number from the board, and the hint to the property group (<c>timeline.view</c>) after the commit.
/// </summary>
internal sealed class TimelineRecorder(InsightsDbContext db, IRealtimeNotifier notifier)
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    public async Task RecordAsync<TEvent>(
        TEvent integrationEvent,
        IntegrationEventContext context,
        Guid? roomId,
        IReadOnlyDictionary<string, string> args,
        CancellationToken cancellationToken)
        where TEvent : class, IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is not { } propertyId || await db.Timeline.AnyAsync(entry => entry.EventId == context.EventId, cancellationToken))
        {
            return;
        }

        var sequences = await db.Database.SqlQuery<long>(
                $"""
                INSERT INTO insights.timeline_sequences (tenant_id, property_id, value) VALUES ({context.TenantId.Value}, {propertyId.Value}, 1)
                ON CONFLICT (tenant_id, property_id) DO UPDATE SET value = insights.timeline_sequences.value + 1
                RETURNING value AS "Value"
                """)
            .ToListAsync(cancellationToken);
        var roomNumber = roomId is { } room
            ? await db.Rooms.AsNoTracking().Where(candidate => candidate.RoomId == room).Select(candidate => candidate.Number).SingleOrDefaultAsync(cancellationToken)
            : null;
        var withRoom = roomNumber is null ? args : new Dictionary<string, string>(args) { ["room"] = roomNumber };
        var entry = new TimelineEntry
        {
            TenantId = context.TenantId,
            PropertyId = propertyId,
            Sequence = sequences[0],
            EventId = context.EventId,
            Type = context.EventType,
            Module = context.EventType.Split('.')[0],
            SummaryKey = $"timeline.{context.EventType}",
            SummaryArgs = JsonSerializer.Serialize(withRoom, _json),
            ActorType = context.ActorType,
            ActorId = context.ActorId,
            RoomId = roomId,
            RoomNumber = roomNumber,
            OccurredAt = context.OccurredAt,
            CorrelationId = context.CorrelationId,
            Payload = JsonSerializer.Serialize(integrationEvent, _json),
        };
        db.Timeline.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.NotifyPropertyAsync(new RealtimeMessage(InsightsMessageTypes.TimelineEntryAdded, TimelineEntryResponse.From(entry), entry.Sequence), cancellationToken);
    }

    public static string Amount(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    public static string Date(DateOnly date) => date.ToString("O", CultureInfo.InvariantCulture);
}
