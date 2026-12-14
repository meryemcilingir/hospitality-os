using FluentValidation;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Idempotency;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Domain.Reservations;
using HospitalityOS.Modules.Reservations.Features.Common;
using HospitalityOS.Modules.Reservations.Features.SearchAvailability;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Reservations.Features.CreateReservation;

/// <summary>
/// Books one or more rooms for <c>[arrival, departure)</c> (R2). Idempotent by <c>Idempotency-Key</c> (E5). Consumes the
/// inventory of every night of every line with optimistic concurrency (R1), snapshots nightly prices and cancellation
/// policies (R3), checks the party against the room type (R9), then publishes <c>reservations.reservation-created</c>.
/// </summary>
internal sealed record CreateReservation(
    DateOnly Arrival,
    DateOnly Departure,
    ReservationSource Source,
    BookerInput Booker,
    string? Notes,
    IReadOnlyList<ReservationLineInput> Lines,
    TimeOnly? ExpectedArrivalTime = null) : ICommand<Result<ReservationResponse>>, IIdempotentCommand;

internal sealed record BookerInput(string FirstName, string LastName, string? Email, string? Phone, string Language, int VipLevel);

internal sealed record ReservationLineInput(Guid RoomTypeId, Guid RatePlanId, int Adults, int Children);

internal sealed class CreateReservationValidator : AbstractValidator<CreateReservation>
{
    public const int MaxLines = 10;

    public CreateReservationValidator()
    {
        RuleFor(request => request.Departure)
            .GreaterThan(request => request.Arrival).WithMessage("Departure must be after arrival (R2).")
            .Must((request, departure) => departure.DayNumber - request.Arrival.DayNumber <= StayLimits.MaxNights)
            .WithMessage($"At most {StayLimits.MaxNights} nights.");
        RuleFor(request => request.Source).IsInEnum()
            .NotEqual(ReservationSource.WalkIn).WithMessage("Walk-ins are created by the walk-in check-in (F3).");
        RuleFor(request => request.Booker).NotNull();
        RuleFor(request => request.Booker.FirstName).NotEmpty().MaximumLength(Booker.NameMaxLength).When(request => request.Booker is not null);
        RuleFor(request => request.Booker.LastName).NotEmpty().MaximumLength(Booker.NameMaxLength).When(request => request.Booker is not null);
        RuleFor(request => request.Booker.Email).MaximumLength(Booker.EmailMaxLength).EmailAddress()
            .When(request => request.Booker is { Email.Length: > 0 });
        RuleFor(request => request.Booker.Phone).Matches(@"^\+?[0-9 ()-]{5,32}$").WithMessage("Digits, spaces, '+', '-', '(' and ')' only.")
            .When(request => request.Booker is { Phone.Length: > 0 });
        RuleFor(request => request.Booker.Language).NotEmpty().Matches("^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,4})?$")
            .When(request => request.Booker is not null);
        RuleFor(request => request.Booker.VipLevel).InclusiveBetween(0, Booker.MaxVipLevel).When(request => request.Booker is not null);
        RuleFor(request => request.Notes).MaximumLength(Reservation.NotesMaxLength);
        RuleFor(request => request.Lines).NotEmpty().Must(lines => lines is null || lines.Count <= MaxLines).WithMessage($"At most {MaxLines} rooms per reservation.");
        RuleForEach(request => request.Lines).ChildRules(line =>
        {
            line.RuleFor(item => item.RoomTypeId).NotEmpty();
            line.RuleFor(item => item.RatePlanId).NotEmpty();
            line.RuleFor(item => item.Adults).InclusiveBetween(1, StayLimits.MaxGuests);
            line.RuleFor(item => item.Children).InclusiveBetween(0, StayLimits.MaxGuests);
        });
    }
}

internal sealed class CreateReservationHandler(ReservationsDbContext db, ITenantContext tenant, IPropertySetupApi setup, ReservationBooking booking, IClock clock)
    : ICommandHandler<CreateReservation, Result<ReservationResponse>>
{
    public async Task<Result<ReservationResponse>> HandleAsync(CreateReservation request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var loaded = await PropertyScope.LoadAsync(tenant, setup, clock, cancellationToken, db);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        var scope = loaded.Value;
        if (request.Arrival < scope.Today)
        {
            return ReservationsErrors.ArrivalInThePast;
        }

        var booked = await booking.BookAsync(
            scope,
            request.Arrival,
            request.Departure,
            request.Source,
            Booker.Create(request.Booker.FirstName, request.Booker.LastName, request.Booker.Email, request.Booker.Phone, request.Booker.Language, request.Booker.VipLevel),
            request.Notes,
            request.ExpectedArrivalTime,
            request.Lines,
            cancellationToken);
        if (booked.IsFailure)
        {
            return booked.Error;
        }

        var (reservation, context) = booked.Value;
        return ReservationResponse.From(reservation, context.RoomTypes.ToDictionary(pair => pair.Key, pair => pair.Value.Code));
    }
}

internal static class CreateReservationEndpoint
{
    /// <summary>
    /// <c>POST /api/reservations</c> with <c>Idempotency-Key</c> (reservations.create): 201 with the reservation; 422
    /// <c>reservations.no_availability</c> when the last room was just sold (F-4).
    /// </summary>
    public static void Map(IEndpointRouteBuilder reservations) =>
        reservations.MapPost(
                string.Empty,
                async (CreateReservation request, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(request, cancellationToken)).ToCreated("/api/reservations", reservation => reservation.Id))
            .WithName("CreateReservation")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Reservations.Create);
}
