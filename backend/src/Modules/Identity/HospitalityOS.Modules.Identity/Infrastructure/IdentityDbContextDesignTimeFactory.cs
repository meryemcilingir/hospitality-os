using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

namespace HospitalityOS.Modules.Identity.Infrastructure;

/// <summary>
/// Used only by <c>dotnet ef migrations add … --project src/Modules/Identity/HospitalityOS.Modules.Identity</c>.
/// Generating a migration needs no database; the placeholder connection string is never opened.
/// </summary>
internal sealed class IdentityDbContextDesignTimeFactory : IDesignTimeDbContextFactory<IdentityDbContext>
{
    private const string Placeholder = "Host=localhost;Database=design_time";

    public IdentityDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>();
        ModuleDbContextOptions.Configure(options, Placeholder, IdentityDbContext.Schema);
        var tenantContext = new TenantContext();
#pragma warning disable CA2000 // Design time only; the data source is never opened.
        return new IdentityDbContext(options.Options, tenantContext, new DbSession(NpgsqlDataSource.Create(Placeholder), tenantContext));
#pragma warning restore CA2000
    }
}
