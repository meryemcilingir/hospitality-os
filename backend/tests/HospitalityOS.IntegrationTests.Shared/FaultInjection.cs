using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.IntegrationTests;

/// <summary>
/// Makes one statement fail inside the database — a trigger that raises for one tenant only, so tests sharing the
/// database are not affected. Used to prove that an atomic operation (ADR-0016) rolls back every module when one of them
/// fails half-way. Dispose removes the trigger.
/// </summary>
public sealed class FaultInjection : IAsyncDisposable
{
    private readonly PostgresFixture _database;
    private readonly string _table;
    private readonly string _name;

    private FaultInjection(PostgresFixture database, string table, string name)
    {
        _database = database;
        _table = table;
        _name = name;
    }

    /// <summary>
    /// Every <paramref name="operation"/> (<c>INSERT</c>, <c>UPDATE</c>, <c>DELETE</c>) on <paramref name="table"/>
    /// (schema-qualified test constant, e.g. <c>frontdesk.stays</c>) for <paramref name="tenantId"/> raises an exception.
    /// </summary>
    public static async Task<FaultInjection> FailOnAsync(PostgresFixture database, string table, string operation, TenantId tenantId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(database);
        var name = $"fault_{Guid.NewGuid():N}";
        var row = operation == "DELETE" ? "OLD" : "NEW";
        await database.ExecuteAsSuperuserAsync(
            $"""
            CREATE FUNCTION public.{name}() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
              IF {row}.tenant_id = '{tenantId.Value}'::uuid THEN
                RAISE EXCEPTION 'injected fault on {table}';
              END IF;
              RETURN {row};
            END $$;
            CREATE TRIGGER {name} BEFORE {operation} ON {table} FOR EACH ROW EXECUTE FUNCTION public.{name}();
            """,
            cancellationToken);
        return new FaultInjection(database, table, name);
    }

    public async ValueTask DisposeAsync() =>
        await _database.ExecuteAsSuperuserAsync(
            $"DROP TRIGGER IF EXISTS {_name} ON {_table}; DROP FUNCTION IF EXISTS public.{_name}();",
            CancellationToken.None);
}
