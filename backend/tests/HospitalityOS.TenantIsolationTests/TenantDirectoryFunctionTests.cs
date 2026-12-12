using HospitalityOS.IntegrationTests;
using Npgsql;

namespace HospitalityOS.TenantIsolationTests;

/// <summary>
/// ADR-0013 §9: <c>platform.directory_names</c> is the only cross-tenant read of tenant and property names. It answers
/// only inside the verified sign-in unit of work (<c>app.user_id</c> set, no <c>app.tenant_id</c>), only for the ids
/// passed in, and only active entries; the tables themselves stay invisible to the application role.
/// </summary>
public sealed class TenantDirectoryFunctionTests(PostgresFixture database)
{
    private const string Call = "SELECT count(*) FROM platform.directory_names(@tenants, @org_tenants, @properties)";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task T7_directory_answers_only_in_the_verified_sign_in_unit_of_work()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var ids = (new[] { tenant.TenantId.Value }, Array.Empty<Guid>(), new[] { tenant.PropertyId.Value });

        Assert.Equal(0, await CountAsync(userId: null, tenantId: null, ids));
        Assert.Equal(0, await CountAsync(userId: Guid.CreateVersion7(), tenantId: tenant.TenantId.Value, ids));
        Assert.Equal(2, await CountAsync(userId: Guid.CreateVersion7(), tenantId: null, ids));
    }

    [Fact]
    public async Task T7_directory_returns_only_requested_active_entries()
    {
        var tenant = await database.CreateTenantAsync(Token);
        await database.CreatePropertyAsync(tenant.TenantId, Token);
        var other = await database.CreateTenantAsync(Token);
        var suspended = await database.CreateTenantAsync(Token);
        await SqlHelpers.ScalarAsync<int>(
            database.SuperuserConnectionString,
            "WITH changed AS (UPDATE platform.tenants SET status = 'Suspended' WHERE id = @id RETURNING 1) SELECT count(*)::int FROM changed",
            Token,
            ("id", suspended.TenantId.Value));

        var propertyLevel = await CountAsync(
            Guid.CreateVersion7(),
            null,
            (new[] { tenant.TenantId.Value, suspended.TenantId.Value }, Array.Empty<Guid>(), new[] { tenant.PropertyId.Value, other.PropertyId.Value, suspended.PropertyId.Value }));
        var organisationLevel = await CountAsync(
            Guid.CreateVersion7(),
            null,
            (new[] { tenant.TenantId.Value }, new[] { tenant.TenantId.Value }, Array.Empty<Guid>()));

        // Tenant + its requested property; the other tenant's property (tenant not requested) and the suspended tenant are absent.
        Assert.Equal(2, propertyLevel);
        // Tenant + both properties, including the one not named.
        Assert.Equal(3, organisationLevel);
    }

    [Fact]
    public async Task T2_application_role_sees_no_tenant_rows_before_or_after_the_directory_call()
    {
        var tenant = await database.CreateTenantAsync(Token);
        await using var connection = new NpgsqlConnection(database.AppConnectionString);
        await connection.OpenAsync(Token);
        await using var transaction = await connection.BeginTransactionAsync(Token);
        await SetAsync(connection, transaction, "app.user_id", Guid.CreateVersion7());

        Assert.Equal(0L, await VisibleTenantRowsAsync(connection, transaction));

        // The function switches app.tenant_id per requested tenant; afterwards the caller is tenant-less again.
        await using (var call = new NpgsqlCommand(Call, connection, transaction))
        {
            call.Parameters.AddWithValue("tenants", new[] { tenant.TenantId.Value });
            call.Parameters.AddWithValue("org_tenants", new[] { tenant.TenantId.Value });
            call.Parameters.AddWithValue("properties", Array.Empty<Guid>());
            Assert.Equal(2L, await call.ExecuteScalarAsync(Token));
        }

        Assert.Equal(0L, await VisibleTenantRowsAsync(connection, transaction));
    }

    private static async Task<long> VisibleTenantRowsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        await using var command = new NpgsqlCommand(
            "SELECT (SELECT count(*) FROM platform.tenants) + (SELECT count(*) FROM platform.properties)", connection, transaction);
        return (long)(await command.ExecuteScalarAsync(Token))!;
    }

    private async Task<long> CountAsync(Guid? userId, Guid? tenantId, (Guid[] Tenants, Guid[] OrgTenants, Guid[] Properties) ids)
    {
        await using var connection = new NpgsqlConnection(database.AppConnectionString);
        await connection.OpenAsync(Token);
        await using var transaction = await connection.BeginTransactionAsync(Token);
        if (userId is { } user)
        {
            await SetAsync(connection, transaction, "app.user_id", user);
        }

        if (tenantId is { } tenant)
        {
            await SetAsync(connection, transaction, "app.tenant_id", tenant);
        }

        await using var command = new NpgsqlCommand(Call, connection, transaction);
        command.Parameters.AddWithValue("tenants", ids.Tenants);
        command.Parameters.AddWithValue("org_tenants", ids.OrgTenants);
        command.Parameters.AddWithValue("properties", ids.Properties);
        return (long)(await command.ExecuteScalarAsync(Token))!;
    }

    private static async Task SetAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string name, Guid value)
    {
        await using var command = new NpgsqlCommand("SELECT set_config(@name, @value, true)", connection, transaction);
        command.Parameters.AddWithValue("name", name);
        command.Parameters.AddWithValue("value", value.ToString());
        await command.ExecuteNonQueryAsync(Token);
    }
}
