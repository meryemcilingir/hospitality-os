using Microsoft.EntityFrameworkCore.Migrations;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// Adds the outbox (publishing modules) and the inbox (consuming modules) to a module schema. The tables are not in the
/// EF model: the publisher, the processor and the consumers use SQL.
/// </summary>
public static class MessagingMigrationExtensions
{
    public static void CreateOutbox(this MigrationBuilder migrationBuilder, string schema)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        migrationBuilder.Sql(MessagingSql.CreateOutbox(schema));
    }

    public static void CreateInbox(this MigrationBuilder migrationBuilder, string schema)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        migrationBuilder.Sql(MessagingSql.CreateInbox(schema));
    }

    public static void DropOutbox(this MigrationBuilder migrationBuilder, string schema)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        migrationBuilder.Sql(MessagingSql.DropOutbox(schema));
    }

    public static void DropInbox(this MigrationBuilder migrationBuilder, string schema)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        migrationBuilder.Sql(MessagingSql.DropInbox(schema));
    }
}
