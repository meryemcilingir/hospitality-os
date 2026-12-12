using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HospitalityOS.Modules.Platform.Infrastructure;

/// <summary>
/// Used only by <c>dotnet ef migrations add … --project src/Modules/Platform/HospitalityOS.Modules.Platform</c>.
/// Generating a migration needs no database; the placeholder connection string is never opened.
/// </summary>
internal sealed class PlatformDbContextDesignTimeFactory : IDesignTimeDbContextFactory<PlatformDbContext>
{
    public PlatformDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PlatformDbContext>();
        ModuleDbContextOptions.Configure(options, "Host=localhost;Database=design_time", PlatformDbContext.Schema);
        return new PlatformDbContext(options.Options, new TenantContext());
    }
}
