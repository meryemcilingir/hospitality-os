using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Persistence;

/// <summary>Provider settings shared by the runtime, migration and design-time configurations of a module DbContext.</summary>
public static class ModuleDbContextOptions
{
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    /// <summary>Runtime: the scope's shared connection (see <see cref="DbSession"/>).</summary>
    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder options, DbConnection connection, string schema)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.UseNpgsql(connection, npgsql => ConfigureNpgsql(npgsql, schema)).UseSnakeCaseNamingConvention();
    }

    /// <summary>Migrations and design time: an own connection from a connection string.</summary>
    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder options, string connectionString, string schema)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.UseNpgsql(connectionString, npgsql => ConfigureNpgsql(npgsql, schema)).UseSnakeCaseNamingConvention();
    }

    // Each module keeps its migration history in its own schema, so modules migrate independently.
    private static void ConfigureNpgsql(NpgsqlDbContextOptionsBuilder npgsql, string schema) =>
        npgsql.MigrationsHistoryTable(MigrationsHistoryTable, schema);
}
