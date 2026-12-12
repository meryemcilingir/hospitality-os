using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace HospitalityOS.BuildingBlocks.Tests.Persistence;

public sealed class RowLevelSecurityMigrationExtensionsTests
{
    [Fact]
    public void T2_enable_emits_enable_force_and_a_fail_closed_policy()
    {
        var builder = new MigrationBuilder("Npgsql.EntityFrameworkCore.PostgreSQL");

        builder.EnableTenantRowLevelSecurity("properties", "platform");

        Assert.Equal(
            [
                """ALTER TABLE "platform"."properties" ENABLE ROW LEVEL SECURITY;""",
                """ALTER TABLE "platform"."properties" FORCE ROW LEVEL SECURITY;""",
                """CREATE POLICY tenant_isolation ON "platform"."properties" USING ("tenant_id" = NULLIF(current_setting('app.tenant_id', true), '')::uuid) WITH CHECK ("tenant_id" = NULLIF(current_setting('app.tenant_id', true), '')::uuid);""",
            ],
            Sql(builder));
    }

    [Fact]
    public void Tenant_column_can_be_the_primary_key_of_the_tenant_registry()
    {
        var builder = new MigrationBuilder("Npgsql.EntityFrameworkCore.PostgreSQL");

        builder.EnableTenantRowLevelSecurity("tenants", "platform", tenantColumn: "id");

        Assert.Contains("""USING ("id" = NULLIF(""", Sql(builder)[2], StringComparison.Ordinal);
    }

    [Fact]
    public void Own_rows_read_policy_is_select_only_and_keyed_by_app_user_id()
    {
        var builder = new MigrationBuilder("Npgsql.EntityFrameworkCore.PostgreSQL");

        builder.EnableOwnRowsRead("memberships", "identity");

        Assert.Equal(
            [
                """CREATE POLICY own_rows_read ON "identity"."memberships" FOR SELECT USING ("user_id" = NULLIF(current_setting('app.user_id', true), '')::uuid);""",
            ],
            Sql(builder));
    }

    [Fact]
    public void Disable_reverts_policy_force_and_enable()
    {
        var builder = new MigrationBuilder("Npgsql.EntityFrameworkCore.PostgreSQL");

        builder.DisableTenantRowLevelSecurity("properties", "platform");

        Assert.Equal(
            [
                """DROP POLICY IF EXISTS tenant_isolation ON "platform"."properties";""",
                """ALTER TABLE "platform"."properties" NO FORCE ROW LEVEL SECURITY;""",
                """ALTER TABLE "platform"."properties" DISABLE ROW LEVEL SECURITY;""",
            ],
            Sql(builder));
    }

    [Fact]
    public void Identifiers_are_quoted()
    {
        var builder = new MigrationBuilder("Npgsql.EntityFrameworkCore.PostgreSQL");

        builder.EnableTenantRowLevelSecurity("odd\"name", "platform");

        Assert.StartsWith("""ALTER TABLE "platform"."odd""name" """, Sql(builder)[0], StringComparison.Ordinal);
    }

    private static List<string> Sql(MigrationBuilder builder) => [.. builder.Operations.Cast<SqlOperation>().Select(operation => operation.Sql)];
}
