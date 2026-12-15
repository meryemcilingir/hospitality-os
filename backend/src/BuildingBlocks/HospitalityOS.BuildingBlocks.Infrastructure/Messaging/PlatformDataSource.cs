using Npgsql;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// Connections of the platform role <c>hos_platform</c> (BYPASSRLS, ADR-0012): only for cross-tenant platform
/// infrastructure — claiming outbox messages, the failed-events administration, outbox health — and the Platform
/// module's demo sandbox registry (task 2.9, ADR-0018). Never used to touch business tables (it has no rights on them);
/// an architecture test allows it in no other module.
/// </summary>
public sealed class PlatformDataSource(string connectionString) : IAsyncDisposable
{
    public NpgsqlDataSource DataSource { get; } = NpgsqlDataSource.Create(connectionString);

    public ValueTask DisposeAsync() => DataSource.DisposeAsync();
}
