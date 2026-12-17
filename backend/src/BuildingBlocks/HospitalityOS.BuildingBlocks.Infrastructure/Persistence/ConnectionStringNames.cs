namespace HospitalityOS.BuildingBlocks.Infrastructure.Persistence;

/// <summary>Connection strings (ADR-0012). Two roles, never interchangeable.</summary>
public static class ConnectionStringNames
{
    /// <summary>
    /// Application role <c>hos_app</c>: NOSUPERUSER, NOBYPASSRLS, not the owner of any table, DML only. Every request
    /// and job uses it, so row-level security always applies.
    /// </summary>
    public const string Database = "Database";

    /// <summary>
    /// Migration role <c>hos_migrator</c>: owns the schemas and tables and runs migrations. Used only by the migration
    /// step (at startup when <c>Database:MigrateOnStartup</c> is true, i.e. in development and tests, otherwise the
    /// one-shot <c>migrate</c> process before the API starts); never by requests, never in the serving API's production environment.
    /// </summary>
    public const string Migrations = "Migrations";

    /// <summary>
    /// Platform role <c>hos_platform</c>: NOSUPERUSER, BYPASSRLS, owns nothing, only the rights migrations grant (the
    /// outbox tables). Used by platform infrastructure only: the outbox processor and the failed-events administration.
    /// </summary>
    public const string Platform = "Platform";
}
