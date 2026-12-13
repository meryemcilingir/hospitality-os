using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HospitalityOS.Modules.FrontDesk.Infrastructure;

/// <summary>
/// Used only by <c>dotnet ef migrations add … --project src/Modules/FrontDesk/HospitalityOS.Modules.FrontDesk</c>.
/// Generating a migration needs no database; the placeholder connection string is never opened.
/// </summary>
internal sealed class FrontDeskDbContextDesignTimeFactory : IDesignTimeDbContextFactory<FrontDeskDbContext>
{
    public FrontDeskDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<FrontDeskDbContext>();
        ModuleDbContextOptions.Configure(options, "Host=localhost;Database=design_time", FrontDeskDbContext.Schema);
        return new FrontDeskDbContext(options.Options, new TenantContext());
    }
}
