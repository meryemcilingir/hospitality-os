using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HospitalityOS.Modules.Reservations.Infrastructure;

/// <summary>
/// Used only by <c>dotnet ef migrations add … --project src/Modules/Reservations/HospitalityOS.Modules.Reservations</c>.
/// Generating a migration needs no database; the placeholder connection string is never opened.
/// </summary>
internal sealed class ReservationsDbContextDesignTimeFactory : IDesignTimeDbContextFactory<ReservationsDbContext>
{
    public ReservationsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ReservationsDbContext>();
        ModuleDbContextOptions.Configure(options, "Host=localhost;Database=design_time", ReservationsDbContext.Schema);
        return new ReservationsDbContext(options.Options, new TenantContext());
    }
}
