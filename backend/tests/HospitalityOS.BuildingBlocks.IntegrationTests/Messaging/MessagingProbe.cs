using System.Collections.Concurrent;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.IntegrationTests;
using Npgsql;

namespace HospitalityOS.BuildingBlocks.IntegrationTests.Messaging;

/// <summary>A probe integration event of the test-only module schema <c>messaging_probe</c>.</summary>
public sealed record NoteRequested(Guid NoteId, string Text, int FailTimes = 0, bool AlwaysFail = false, bool Chain = false) : IIntegrationEvent
{
    public const string Schema = "messaging_probe";

    public static string EventType => "messaging_probe.note-requested";

    public static int SchemaVersion => 1;
}

/// <summary>Published by <see cref="ChainConsumer"/> while handling <see cref="NoteRequested"/> (causation chain).</summary>
public sealed record NoteAcknowledged(Guid NoteId) : IIntegrationEvent
{
    public static string EventType => "messaging_probe.note-acknowledged";

    public static int SchemaVersion => 1;
}

/// <summary>
/// A probe event of a second test-only outbox, <c>messaging_probe_fast</c> (outbox only; its consumer sits in the
/// <c>messaging_probe</c> inbox): shows that one outbox's loop does not wait for another's.
/// </summary>
public sealed record Pinged(Guid NoteId) : IIntegrationEvent
{
    public const string Schema = "messaging_probe_fast";

    public static string EventType => "messaging_probe_fast.pinged";

    public static int SchemaVersion => 1;
}

/// <summary>A registered outbox whose table does not exist: every pass of its loop fails.</summary>
public static class BrokenOutbox
{
    public const string Schema = "messaging_probe_broken";
}

public sealed record RequestPing(Pinged Event) : ICommand<Result<Guid>>;

internal sealed class RequestPingHandler(IIntegrationEventPublisher publisher) : ICommandHandler<RequestPing, Result<Guid>>
{
    public async Task<Result<Guid>> HandleAsync(RequestPing request, CancellationToken cancellationToken) =>
        await publisher.PublishAsync(request.Event, cancellationToken);
}

/// <summary>Holds <see cref="GateConsumer"/> (and with it the probe outbox's loop) until released.</summary>
public sealed class ConsumerGate
{
    public const string HoldText = "hold";

    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>A gate that never holds: hosts that drive the probe outbox by hand must not hang on a left-over held note.</summary>
    public static ConsumerGate Open()
    {
        var gate = new ConsumerGate();
        gate.Release();
        return gate;
    }

    public void Release() => _released.TrySetResult();

    public Task WaitAsync(CancellationToken cancellationToken) => _released.Task.WaitAsync(cancellationToken);
}

/// <summary>A slow consumer: a note with the text <see cref="ConsumerGate.HoldText"/> waits for the gate.</summary>
internal sealed class GateConsumer(DbSession session, ConsumerGate gate) : IIntegrationEventHandler<NoteRequested>
{
    public async Task HandleAsync(NoteRequested integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        if (integrationEvent.Text == ConsumerGate.HoldText)
        {
            await gate.WaitAsync(cancellationToken);
            await Handled.RecordAsync(session, nameof(GateConsumer), integrationEvent.NoteId, context, cancellationToken);
        }
    }
}

internal sealed class PingWriter(DbSession session) : IIntegrationEventHandler<Pinged>
{
    public Task HandleAsync(Pinged integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken) =>
        Handled.RecordAsync(session, nameof(PingWriter), integrationEvent.NoteId, context, cancellationToken);
}

/// <summary>Publishes <see cref="NoteRequested"/> inside its unit of work; optionally fails afterwards (rule E1).</summary>
public sealed record RequestNote(NoteRequested Event, bool FailCommand = false) : ICommand<Result<Guid>>;

internal sealed class RequestNoteHandler(IIntegrationEventPublisher publisher) : ICommandHandler<RequestNote, Result<Guid>>
{
    public async Task<Result<Guid>> HandleAsync(RequestNote request, CancellationToken cancellationToken)
    {
        var id = await publisher.PublishAsync(request.Event, cancellationToken);
        return request.FailCommand ? Error.BusinessRule("testing.note_rejected", "The note was rejected after publishing.") : id;
    }
}

/// <summary>Controls the flaky consumer per event and counts its attempts.</summary>
public sealed class FlakyState
{
    private readonly ConcurrentDictionary<Guid, int> _attempts = new();
    private readonly ConcurrentDictionary<Guid, bool> _healed = new();

    public int Attempts(Guid noteId) => _attempts.GetValueOrDefault(noteId);

    public void Heal(Guid noteId) => _healed[noteId] = true;

    public bool ShouldFail(NoteRequested note)
    {
        var attempt = _attempts.AddOrUpdate(note.NoteId, 1, (_, count) => count + 1);
        return !_healed.ContainsKey(note.NoteId) && (note.AlwaysFail || attempt <= note.FailTimes);
    }
}

/// <summary>Records every successful handling in <c>messaging_probe.handled</c> (in the consumer's transaction).</summary>
internal static class Handled
{
    public static async Task RecordAsync(DbSession session, string consumer, Guid noteId, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO messaging_probe.handled (event_id, consumer, note_id, tenant_id, property_id, correlation_id, causation_id, current_tenant)
            VALUES (@event_id, @consumer, @note_id, @tenant_id, @property_id, @correlation_id, @causation_id, current_setting('app.tenant_id', true))
            """,
            session.Connection,
            session.CurrentTransaction);
        command.Parameters.AddWithValue("event_id", context.EventId);
        command.Parameters.AddWithValue("consumer", consumer);
        command.Parameters.AddWithValue("note_id", noteId);
        command.Parameters.AddWithValue("tenant_id", context.TenantId.Value);
        command.Parameters.AddWithValue("property_id", (object?)context.PropertyId?.Value ?? DBNull.Value);
        command.Parameters.AddWithValue("correlation_id", (object?)context.CorrelationId ?? DBNull.Value);
        command.Parameters.AddWithValue("causation_id", (object?)context.CausationId ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

/// <summary>Always succeeds: counts deliveries (duplicates would show as two rows).</summary>
internal sealed class NoteWriter(DbSession session) : IIntegrationEventHandler<NoteRequested>
{
    public Task HandleAsync(NoteRequested integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken) =>
        Handled.RecordAsync(session, nameof(NoteWriter), integrationEvent.NoteId, context, cancellationToken);
}

/// <summary>Fails as the event says (transient or permanent); its row is written first, so a failure must roll it back.</summary>
internal sealed class FlakyConsumer(DbSession session, FlakyState state) : IIntegrationEventHandler<NoteRequested>
{
    public async Task HandleAsync(NoteRequested integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        await Handled.RecordAsync(session, nameof(FlakyConsumer), integrationEvent.NoteId, context, cancellationToken);
        if (state.ShouldFail(integrationEvent))
        {
            throw new InvalidOperationException($"Flaky consumer failed for note {integrationEvent.NoteId}.");
        }
    }
}

/// <summary>Publishes a follow-up event while handling, to test causation.</summary>
internal sealed class ChainConsumer(IIntegrationEventPublisher publisher) : IIntegrationEventHandler<NoteRequested>
{
    public async Task HandleAsync(NoteRequested integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        if (integrationEvent.Chain)
        {
            await publisher.PublishAsync(new NoteAcknowledged(integrationEvent.NoteId), cancellationToken);
        }
    }
}

internal sealed class AcknowledgementWriter(DbSession session) : IIntegrationEventHandler<NoteAcknowledged>
{
    public Task HandleAsync(NoteAcknowledged integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken) =>
        Handled.RecordAsync(session, nameof(AcknowledgementWriter), integrationEvent.NoteId, context, cancellationToken);
}

/// <summary>Creates <c>messaging_probe</c> like a module migration would: outbox, inbox and a business table, all with forced RLS.</summary>
internal static class MessagingProbeSchema
{
    private static readonly SemaphoreSlim _lock = new(1, 1);
    private static bool _created;

    public static async Task EnsureCreatedAsync(PostgresFixture database, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_created)
            {
                return;
            }

            await using var connection = new NpgsqlConnection(database.MigratorConnectionString);
            await connection.OpenAsync(cancellationToken);
            await connection.ExecuteAsync(
                $"""
                CREATE SCHEMA {NoteRequested.Schema};
                {MessagingSql.CreateOutbox(NoteRequested.Schema)}
                CREATE SCHEMA {Pinged.Schema};
                {MessagingSql.CreateOutbox(Pinged.Schema)}
                {MessagingSql.CreateInbox(NoteRequested.Schema)}
                CREATE TABLE messaging_probe.handled (
                    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY, event_id uuid NOT NULL, consumer text NOT NULL, note_id uuid NOT NULL,
                    tenant_id uuid NOT NULL, property_id uuid NULL, correlation_id text NULL, causation_id uuid NULL, current_tenant text NULL);
                ALTER TABLE messaging_probe.handled ENABLE ROW LEVEL SECURITY;
                ALTER TABLE messaging_probe.handled FORCE ROW LEVEL SECURITY;
                CREATE POLICY tenant_isolation ON messaging_probe.handled
                    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
                    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
                """,
                null,
                cancellationToken);
            _created = true;
        }
        finally
        {
            _lock.Release();
        }
    }
}
