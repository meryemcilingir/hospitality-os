using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.Platform.Contracts;
using HospitalityOS.Modules.Platform.Domain.Properties;
using HospitalityOS.Modules.Platform.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Platform.Features.PropertyRegistry;

/// <summary>
/// <see cref="IPropertyRegistry"/> over <c>platform.properties</c>. The tenant query filter (T1) and RLS (T2) restrict it
/// to the current tenant, so a property of another tenant is reported as absent.
/// </summary>
internal sealed class PropertyRegistry(PlatformDbContext db) : IPropertyRegistry
{
    public Task<bool> IsActivePropertyAsync(PropertyId propertyId, CancellationToken cancellationToken) =>
        db.Properties.AnyAsync(property => property.Id == propertyId && property.Status == PropertyStatus.Active, cancellationToken);
}
