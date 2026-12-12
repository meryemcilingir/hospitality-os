using System.Reflection;
using System.Text.Json;
using HospitalityOS.BuildingBlocks.Auditing;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Observability;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using NpgsqlTypes;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Auditing;

/// <summary>
/// Writes an audit entry for every insert, update and delete of an <see cref="AuditedAttribute"/> entity (task 0.9).
/// Changes are captured before <c>SaveChanges</c> (original values still known) and written after it succeeded, on
/// the same connection and transaction, so the entry commits or rolls back with the change. Audited entities can
/// only be saved inside a tenant unit of work: an entry without tenant or transaction would be lost or rejected.
/// </summary>
internal sealed class AuditSaveChangesInterceptor(
    DbSession session,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    ICorrelationContext correlation,
    IHttpContextAccessor httpContextAccessor,
    IClock clock)
    : SaveChangesInterceptor
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);
    private readonly Dictionary<DbContext, List<AuditLogEntry>> _pending = [];

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Capture(eventData);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        if (Take(eventData.Context) is { Count: > 0 } entries)
        {
            using var command = InsertCommand(entries);
            command.ExecuteNonQuery();
        }

        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        if (Take(eventData.Context) is { Count: > 0 } entries)
        {
            await using var command = InsertCommand(entries);
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        return result;
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Take(eventData.Context);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Take(eventData.Context);
        return Task.CompletedTask;
    }

    private void Capture(DbContextEventData eventData)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        if (eventData.Context is not { } context)
        {
            return;
        }

        var changed = context.ChangeTracker.Entries()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                && entry.Metadata.ClrType.IsDefined(typeof(AuditedAttribute), inherit: false))
            .ToList();
        if (changed.Count == 0)
        {
            return;
        }

        if (session.CurrentTransaction is null || session.IsTenantless)
        {
            throw new InvalidOperationException(
                "Audited entities can only be saved inside a tenant unit of work (dispatcher command), so the audit entry " +
                "commits together with the change.");
        }

        var tenantId = tenantContext.RequireTenantId();
        var now = clock.UtcNow;
        var http = httpContextAccessor.HttpContext;
        var entries = changed
            .Select(entry => Describe(entry, tenantId, now, http))
            .OfType<AuditLogEntry>()
            .ToList();
        _pending[context] = entries;
    }

    private AuditLogEntry? Describe(EntityEntry entry, TenantId tenantId, DateTimeOffset now, HttpContext? http)
    {
        var properties = entry.Properties
            .Where(property => property.Metadata.PropertyInfo?.IsDefined(typeof(NotAuditedAttribute)) != true)
            .ToList();

        var (action, before, after) = entry.State switch
        {
            EntityState.Added => ("Created", null, Snapshot(properties, current: true)),
            EntityState.Deleted => ("Deleted", Snapshot(properties, current: false), null),
            _ => ("Updated", Snapshot(properties.Where(property => property.IsModified), current: false),
                Snapshot(properties.Where(property => property.IsModified), current: true)),
        };

        // An update that only touched unaudited properties leaves nothing to record.
        if (entry.State == EntityState.Modified && before is null)
        {
            return null;
        }

        var key = entry.Metadata.FindPrimaryKey()!.Properties.Select(property => ProviderValue(entry.Property(property.Name)));
        return new AuditLogEntry
        {
            Id = Guid.CreateVersion7(now),
            TenantId = tenantId,
            PropertyId = tenantContext.PropertyId,
            UserId = currentUser.UserId,
            Action = action,
            EntityType = $"{entry.Metadata.GetSchema()}.{entry.Metadata.GetTableName()}",
            EntityId = string.Join('/', key.Select(value => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture))),
            Before = before,
            After = after,
            Ip = http?.Connection.RemoteIpAddress?.ToString(),
            UserAgent = Truncate(http?.Request.Headers.UserAgent.ToString(), 512),
            CorrelationId = correlation.CorrelationId,
            OccurredAt = now,
        };
    }

    private static string? Snapshot(IEnumerable<PropertyEntry> properties, bool current)
    {
        var values = properties.ToDictionary(
            property => JsonNamingPolicy.CamelCase.ConvertName(property.Metadata.Name),
            property => ProviderValue(property, current),
            StringComparer.Ordinal);
        return values.Count == 0 ? null : JsonSerializer.Serialize(values, _json);
    }

    // Strongly typed ids and enums are stored as their database values (uuid, text), not as nested objects.
    private static object? ProviderValue(PropertyEntry property, bool current = true)
    {
        var value = current ? property.CurrentValue : property.OriginalValue;
        var converter = property.Metadata.GetTypeMapping().Converter;
        return value is null || converter is null ? value : converter.ConvertToProvider(value);
    }

    private static string? Truncate(string? value, int length) =>
        string.IsNullOrEmpty(value) ? null : value.Length <= length ? value : value[..length];

    private List<AuditLogEntry>? Take(DbContext? context)
    {
        if (context is null || !_pending.Remove(context, out var entries))
        {
            return null;
        }

        return entries;
    }

    private NpgsqlCommand InsertCommand(List<AuditLogEntry> entries)
    {
        var command = new NpgsqlCommand { Connection = session.Connection, Transaction = session.CurrentTransaction };
        var sql = new System.Text.StringBuilder();
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            sql.Append(System.Globalization.CultureInfo.InvariantCulture, $"""
                INSERT INTO audit.audit_logs (id, tenant_id, property_id, user_id, impersonator_id, action, entity_type, entity_id,
                                              before, after, ip, user_agent, correlation_id, occurred_at)
                VALUES (@id{index}, @tenant{index}, @property{index}, @user{index}, NULL, @action{index}, @type{index}, @entity{index},
                        @before{index}, @after{index}, @ip{index}, @agent{index}, @correlation{index}, @at{index});
                """);
            command.Parameters.AddWithValue($"id{index}", entry.Id);
            command.Parameters.AddWithValue($"tenant{index}", entry.TenantId.Value);
            command.Parameters.AddWithValue($"property{index}", (object?)entry.PropertyId?.Value ?? DBNull.Value);
            command.Parameters.AddWithValue($"user{index}", (object?)entry.UserId?.Value ?? DBNull.Value);
            command.Parameters.AddWithValue($"action{index}", entry.Action);
            command.Parameters.AddWithValue($"type{index}", entry.EntityType);
            command.Parameters.AddWithValue($"entity{index}", entry.EntityId);
            command.Parameters.AddWithValue($"before{index}", NpgsqlDbType.Jsonb, (object?)entry.Before ?? DBNull.Value);
            command.Parameters.AddWithValue($"after{index}", NpgsqlDbType.Jsonb, (object?)entry.After ?? DBNull.Value);
            command.Parameters.AddWithValue($"ip{index}", (object?)entry.Ip ?? DBNull.Value);
            command.Parameters.AddWithValue($"agent{index}", (object?)entry.UserAgent ?? DBNull.Value);
            command.Parameters.AddWithValue($"correlation{index}", (object?)entry.CorrelationId ?? DBNull.Value);
            command.Parameters.AddWithValue($"at{index}", entry.OccurredAt);
        }

#pragma warning disable CA2100 // Built from constant fragments; every value is a parameter.
        command.CommandText = sql.ToString();
#pragma warning restore CA2100
        return command;
    }
}
