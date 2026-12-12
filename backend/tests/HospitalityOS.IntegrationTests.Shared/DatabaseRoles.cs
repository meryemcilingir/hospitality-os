namespace HospitalityOS.IntegrationTests;

/// <summary>Role names created by deploy/postgres/init/01-roles.sh (ADR-0012).</summary>
public static class DatabaseRoles
{
    public const string Migrator = "hos_migrator";
    public const string App = "hos_app";
    public const string Platform = "hos_platform";
}
