using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HospitalityOS.Modules.PropertySetup.Infrastructure;

/// <summary>
/// Used only by <c>dotnet ef migrations add … --project src/Modules/PropertySetup/HospitalityOS.Modules.PropertySetup</c>.
/// Generating a migration needs no database; the placeholder connection string is never opened.
/// </summary>
internal sealed class PropertySetupDbContextDesignTimeFactory : IDesignTimeDbContextFactory<PropertySetupDbContext>
{
    public PropertySetupDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PropertySetupDbContext>();
        ModuleDbContextOptions.Configure(options, "Host=localhost;Database=design_time", PropertySetupDbContext.Schema);
        return new PropertySetupDbContext(options.Options, new TenantContext());
    }
}
