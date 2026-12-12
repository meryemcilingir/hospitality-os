using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.IntegrationTests;
using Npgsql;

namespace HospitalityOS.TenantIsolationTests.Probes;

/// <summary>What a handler sees of its database session. Test-only requests; the product has no such endpoint.</summary>
public sealed record SessionSnapshot(
    string CurrentUser,
    string? TenantSetting,
    bool ReadOnly,
    int BackendPid,
    Guid[] VisiblePropertyIds,
    Guid? ContextPropertyId);

/// <summary>Reads the session as a query (read-only unit of work).</summary>
public sealed record GetSessionSnapshot : IQuery<Result<SessionSnapshot>>;

/// <summary>Reads the session as a command (read-write unit of work).</summary>
public sealed record CaptureSessionSnapshot : ICommand<Result<SessionSnapshot>>;

public enum ProbeOutcome
{
    Succeed,
    Fail,
    Throw,
}

/// <summary>Inserts a property for the scope's tenant, then ends as told.</summary>
public sealed record InsertProbeProperty(Guid PropertyId, ProbeOutcome Outcome) : ICommand<Result>;

/// <summary>A query that tries to write; the read-only transaction must reject it.</summary>
public sealed record WriteFromQuery(Guid PropertyId) : IQuery<Result>;

/// <summary>Counts handler invocations, to prove fail-closed paths never reach a handler.</summary>
public sealed class ProbeCalls
{
    private int _count;

    public int Count => _count;

    public void Record() => Interlocked.Increment(ref _count);
}

internal sealed class GetSessionSnapshotHandler(DbSession session, ITenantContext tenantContext, ProbeCalls calls)
    : IQueryHandler<GetSessionSnapshot, Result<SessionSnapshot>>
{
    public Task<Result<SessionSnapshot>> HandleAsync(GetSessionSnapshot request, CancellationToken cancellationToken)
    {
        calls.Record();
        return SessionProbe.SnapshotAsync(session, tenantContext, cancellationToken);
    }
}

internal sealed class CaptureSessionSnapshotHandler(DbSession session, ITenantContext tenantContext, ProbeCalls calls)
    : ICommandHandler<CaptureSessionSnapshot, Result<SessionSnapshot>>
{
    public Task<Result<SessionSnapshot>> HandleAsync(CaptureSessionSnapshot request, CancellationToken cancellationToken)
    {
        calls.Record();
        return SessionProbe.SnapshotAsync(session, tenantContext, cancellationToken);
    }
}

internal sealed class InsertProbePropertyHandler(DbSession session, ITenantContext tenantContext, ProbeCalls calls)
    : ICommandHandler<InsertProbeProperty, Result>
{
    public async Task<Result> HandleAsync(InsertProbeProperty request, CancellationToken cancellationToken)
    {
        calls.Record();
        await SessionProbe.InsertPropertyAsync(session, tenantContext.RequireTenantId(), request.PropertyId, cancellationToken);

        return request.Outcome switch
        {
            ProbeOutcome.Succeed => Result.Success(),
            ProbeOutcome.Fail => Error.BusinessRule("testing.probe_failed", "The probe was told to fail."),
            _ => throw new InvalidOperationException("The probe was told to throw."),
        };
    }
}

internal sealed class WriteFromQueryHandler(DbSession session, ITenantContext tenantContext) : IQueryHandler<WriteFromQuery, Result>
{
    public async Task<Result> HandleAsync(WriteFromQuery request, CancellationToken cancellationToken)
    {
        await SessionProbe.InsertPropertyAsync(session, tenantContext.RequireTenantId(), request.PropertyId, cancellationToken);
        return Result.Success();
    }
}

internal static class SessionProbe
{
    public static async Task<Result<SessionSnapshot>> SnapshotAsync(DbSession session, ITenantContext tenantContext, CancellationToken cancellationToken)
    {
        const string Sql = """
            SELECT current_user,
                   current_setting('app.tenant_id', true),
                   current_setting('transaction_read_only') = 'on',
                   pg_backend_pid(),
                   coalesce((SELECT array_agg(id ORDER BY id) FROM platform.properties), '{}')
            """;

        await using var command = new NpgsqlCommand(Sql, session.Connection, session.CurrentTransaction);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);

        return new SessionSnapshot(
            reader.GetString(0),
            reader.IsDBNull(1) ? null : reader.GetString(1),
            reader.GetBoolean(2),
            reader.GetInt32(3),
            reader.GetFieldValue<Guid[]>(4),
            tenantContext.PropertyId?.Value);
    }

    public static Task InsertPropertyAsync(DbSession session, TenantId tenantId, Guid propertyId, CancellationToken cancellationToken)
    {
        var sql = $"""
            INSERT INTO platform.properties (id, tenant_id, name, status, created_at)
            VALUES ('{propertyId}', '{tenantId}', 'Probe hotel', 'Active', now())
            """;
        return session.Connection.ExecuteAsync(sql, session.CurrentTransaction, cancellationToken);
    }
}
