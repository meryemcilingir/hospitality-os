using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using Npgsql;
using NpgsqlTypes;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Idempotency;

internal enum IdempotencyClaimKind
{
    /// <summary>First request with this key (or the previous record expired): execute the command.</summary>
    New,

    /// <summary>Same key, same request, already completed: return the stored result.</summary>
    Replay,

    /// <summary>Same key, different request: 422.</summary>
    Mismatch,

    /// <summary>Same key, still running in another transaction: 409.</summary>
    InProgress,
}

internal sealed record IdempotencyClaim(IdempotencyClaimKind Kind, string? Response = null);

/// <summary>
/// Rule E5 in SQL, on the connection and inside the transaction of the current unit of work (tenant RLS applies).
/// A transaction-scoped advisory lock on (tenant, key) marks a request as running: a concurrent duplicate cannot take
/// it and gets 409 instead of waiting. The record is inserted only when the command succeeded, in the same transaction
/// as its state change, so a crash or a failure leaves no record and the key can be retried.
/// </summary>
internal sealed class IdempotencyStore(DbSession session, ITenantContext tenantContext, IClock clock)
{
    /// <summary>Records are kept for 24 hours (E5).</summary>
    public static readonly TimeSpan RetentionPeriod = TimeSpan.FromHours(24);

    // First half of the two-int advisory lock key: separates idempotency locks from any other advisory lock.
    private const int LockClass = 0x1D3_0001;

    public async Task<IdempotencyClaim> ClaimAsync(string key, string requestType, byte[] requestHash, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.RequireTenantId();
        var transaction = session.CurrentTransaction
            ?? throw new InvalidOperationException("Idempotency needs the command's unit of work; register it inside the transaction behaviour.");

        await using (var lockCommand = Command("SELECT pg_try_advisory_xact_lock(@class, @object)", transaction))
        {
            lockCommand.Parameters.AddWithValue("class", LockClass);
            lockCommand.Parameters.AddWithValue("object", LockObject(tenantId, key));
            if (!(bool)(await lockCommand.ExecuteScalarAsync(cancellationToken))!)
            {
                return new IdempotencyClaim(IdempotencyClaimKind.InProgress);
            }
        }

        await using var select = Command(
            """
            DELETE FROM idempotency.idempotency_records WHERE tenant_id = @tenant_id AND key = @key AND expires_at <= @now;
            SELECT request_type, request_hash, response::text FROM idempotency.idempotency_records
            WHERE tenant_id = @tenant_id AND key = @key;
            """,
            transaction);
        select.Parameters.AddWithValue("tenant_id", tenantId.Value);
        select.Parameters.AddWithValue("key", key);
        select.Parameters.AddWithValue("now", clock.UtcNow);

        await using var reader = await select.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new IdempotencyClaim(IdempotencyClaimKind.New);
        }

        var sameRequest = reader.GetString(0) == requestType && reader.GetFieldValue<byte[]>(1).AsSpan().SequenceEqual(requestHash);
        return sameRequest
            ? new IdempotencyClaim(IdempotencyClaimKind.Replay, reader.GetString(2))
            : new IdempotencyClaim(IdempotencyClaimKind.Mismatch);
    }

    public async Task CompleteAsync(string key, string requestType, byte[] requestHash, string response, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.RequireTenantId();
        var transaction = session.CurrentTransaction
            ?? throw new InvalidOperationException("Idempotency needs the command's unit of work.");
        var now = clock.UtcNow;

        await using var insert = Command(
            """
            INSERT INTO idempotency.idempotency_records (id, tenant_id, key, request_type, request_hash, response, created_at, expires_at)
            VALUES (@id, @tenant_id, @key, @request_type, @request_hash, @response, @created_at, @expires_at)
            """,
            transaction);
        insert.Parameters.AddWithValue("id", Guid.CreateVersion7(now));
        insert.Parameters.AddWithValue("tenant_id", tenantId.Value);
        insert.Parameters.AddWithValue("key", key);
        insert.Parameters.AddWithValue("request_type", requestType);
        insert.Parameters.AddWithValue("request_hash", requestHash);
        insert.Parameters.AddWithValue("response", NpgsqlDbType.Jsonb, response);
        insert.Parameters.AddWithValue("created_at", now);
        insert.Parameters.AddWithValue("expires_at", now + RetentionPeriod);
        await insert.ExecuteNonQueryAsync(cancellationToken);
    }

    private NpgsqlCommand Command(string sql, NpgsqlTransaction transaction) => new(sql, session.Connection, transaction);

    private static int LockObject(TenantId tenantId, string key) =>
        BinaryPrimitives.ReadInt32BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes($"{tenantId}:{key}")));
}
