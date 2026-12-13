using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.Reservations.Contracts;
using HospitalityOS.Modules.Reservations.Domain.Reservations;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Reservations.Features.Common;

/// <summary>Loads a reservation of the property with lines and nights, tracked for a change.</summary>
internal static class ReservationLoader
{
    public static Task<Reservation?> LoadAsync(ReservationsDbContext db, ReservationId id, PropertyId propertyId, CancellationToken cancellationToken) =>
        db.Reservations
            .Include(reservation => reservation.Lines)
            .ThenInclude(line => line.Nights)
            .AsSplitQuery()
            .SingleOrDefaultAsync(reservation => reservation.Id == id && reservation.PropertyId == propertyId, cancellationToken);
}
