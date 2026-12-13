using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HospitalityOS.Modules.Insights.Infrastructure;

/// <summary>
/// Used only by <c>dotnet ef migrations add … --project src/Modules/Insights/HospitalityOS.Modules.Insights</c>.
/// Generating a migration needs no database; the placeholder connection string is never opened.
/// </summary>
internal sealed class InsightsDbContextDesignTimeFactory : IDesignTimeDbContextFactory<InsightsDbContext>
{
    public InsightsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<InsightsDbContext>();
        ModuleDbContextOptions.Configure(options, "Host=localhost;Database=design_time", InsightsDbContext.Schema);
        return new InsightsDbContext(options.Options, new TenantContext());
    }
}
