using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HospitalityOS.Modules.Billing.Infrastructure;

/// <summary>
/// Used only by <c>dotnet ef migrations add … --project src/Modules/Billing/HospitalityOS.Modules.Billing</c>.
/// Generating a migration needs no database; the placeholder connection string is never opened.
/// </summary>
internal sealed class BillingDbContextDesignTimeFactory : IDesignTimeDbContextFactory<BillingDbContext>
{
    public BillingDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<BillingDbContext>();
        ModuleDbContextOptions.Configure(options, "Host=localhost;Database=design_time", BillingDbContext.Schema);
        return new BillingDbContext(options.Options, new TenantContext());
    }
}
