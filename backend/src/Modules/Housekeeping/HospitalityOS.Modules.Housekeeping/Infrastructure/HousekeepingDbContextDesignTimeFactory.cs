using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HospitalityOS.Modules.Housekeeping.Infrastructure;

/// <summary>
/// Used only by <c>dotnet ef migrations add … --project src/Modules/Housekeeping/HospitalityOS.Modules.Housekeeping</c>.
/// Generating a migration needs no database; the placeholder connection string is never opened.
/// </summary>
internal sealed class HousekeepingDbContextDesignTimeFactory : IDesignTimeDbContextFactory<HousekeepingDbContext>
{
    public HousekeepingDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<HousekeepingDbContext>();
        ModuleDbContextOptions.Configure(options, "Host=localhost;Database=design_time", HousekeepingDbContext.Schema);
        return new HousekeepingDbContext(options.Options, new TenantContext());
    }
}
