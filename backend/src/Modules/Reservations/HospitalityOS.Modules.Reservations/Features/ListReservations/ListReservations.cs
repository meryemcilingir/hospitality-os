using FluentValidation;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Domain.Reservations;
using HospitalityOS.Modules.Reservations.Features.Assignments;
using HospitalityOS.Modules.Reservations.Features.CreateReservation;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Reservations.Features.ListReservations;

/// <summary>
/// Reservations of the current property by arrival and/or departure date range (inclusive) and optional status — the
/// front desk's arrivals and departures lists (task 1.13) and the demo seed's day routine. At least one range is required;
/// each covers at most <see cref="ListReservationsValidator.MaxDays"/> days and the result at most
/// <see cref="ListReservationsValidator.MaxResults"/> reservations, ordered by arrival, then booker name.
/// </summary>
internal sealed record ListReservations(
    DateOnly? ArrivalFrom,
    DateOnly? ArrivalTo,
    DateOnly? DepartureFrom,
    DateOnly? DepartureTo,
    ReservationStatus? Status) : IQuery<Result<IReadOnlyList<ReservationResponse>>>;

internal sealed class ListReservationsValidator : AbstractValidator<ListReservations>
{
    public const int MaxDays = 62;
    public const int MaxResults = 300;

    public ListReservationsValidator()
    {
        RuleFor(request => request)
            .Must(request => (request.ArrivalFrom is not null && request.ArrivalTo is not null) || (request.DepartureFrom is not null && request.DepartureTo is not null))
            .WithName("arrivalFrom")
            .WithMessage("Give an arrival range (arrivalFrom, arrivalTo) or a departure range (departureFrom, departureTo).");
        RuleFor(request => request.ArrivalTo)
            .Must((request, to) => IsValidRange(request.ArrivalFrom, to))
            .WithMessage($"'arrivalTo' must not be before 'arrivalFrom'; at most {MaxDays} days.");
        RuleFor(request => request.DepartureTo)
            .Must((request, to) => IsValidRange(request.DepartureFrom, to))
            .WithMessage($"'departureTo' must not be before 'departureFrom'; at most {MaxDays} days.");
        RuleFor(request => request.Status).IsInEnum();
    }

    private static bool IsValidRange(DateOnly? from, DateOnly? to) =>
        (from, to) switch
        {
            (null, null) => true,
            ({ } start, { } end) => end >= start && end.DayNumber - start.DayNumber < MaxDays,
            _ => false,
        };
}

internal sealed class ListReservationsHandler(ReservationsDbContext db, ITenantContext tenant, IPropertySetupApi setup, RoomAssignments assignments)
    : IQueryHandler<ListReservations, Result<IReadOnlyList<ReservationResponse>>>
{
    public async Task<Result<IReadOnlyList<ReservationResponse>>> HandleAsync(ListReservations request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var query = db.Reservations.AsNoTracking().Where(reservation => reservation.PropertyId == propertyId);
        if (request is { ArrivalFrom: { } arrivalFrom, ArrivalTo: { } arrivalTo })
        {
            query = query.Where(reservation => reservation.Arrival >= arrivalFrom && reservation.Arrival <= arrivalTo);
        }

        if (request is { DepartureFrom: { } departureFrom, DepartureTo: { } departureTo })
        {
            query = query.Where(reservation => reservation.Departure >= departureFrom && reservation.Departure <= departureTo);
        }

        if (request.Status is { } status)
        {
            query = query.Where(reservation => reservation.Status == status);
        }

        var reservations = await query
            .Include(reservation => reservation.Lines)
            .ThenInclude(line => line.Nights)
            .AsSplitQuery()
            .OrderBy(reservation => reservation.Arrival)
            .ThenBy(reservation => reservation.Booker.LastName)
            .ThenBy(reservation => reservation.Booker.FirstName)
            .ThenBy(reservation => reservation.Id)
            .Take(ListReservationsValidator.MaxResults)
            .ToListAsync(cancellationToken);

        var codes = (await setup.GetRoomTypesAsync(propertyId, cancellationToken)).ToDictionary(type => type.Id.Value, type => type.Code);
        var numbers = await assignments.RoomNumbersAsync(propertyId, cancellationToken);
        var result = new List<ReservationResponse>(reservations.Count);
        foreach (var reservation in reservations)
        {
            var active = await assignments.ActiveOfAsync(reservation, cancellationToken);
            result.Add(ReservationResponse.From(reservation, codes, active, numbers, await assignments.BlockedSegmentsAsync(active, cancellationToken)));
        }

        return result;
    }
}

internal static class ListReservationsEndpoint
{
    /// <summary><c>GET /api/reservations?arrivalFrom&amp;arrivalTo&amp;departureFrom&amp;departureTo&amp;status</c> (reservations.view).</summary>
    public static void Map(IEndpointRouteBuilder reservations) =>
        reservations.MapGet(
                string.Empty,
                async (DateOnly? arrivalFrom, DateOnly? arrivalTo, DateOnly? departureFrom, DateOnly? departureTo, ReservationStatus? status, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new ListReservations(arrivalFrom, arrivalTo, departureFrom, departureTo, status), cancellationToken)).ToHttpResult())
            .WithName("ListReservations")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.Reservations.View);
}
