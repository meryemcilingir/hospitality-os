using FluentValidation;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Idempotency;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Reservations.Domain.Rates;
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
    IReadOnlyList<ReservationLineInput> Lines) : ICommand<Result<ReservationResponse>>, IIdempotentCommand;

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

internal sealed class CreateReservationHandler(
    ReservationsDbContext db,
    ITenantContext tenant,
    IPropertySetupApi setup,
    InventoryConsumption inventory,
    IIntegrationEventPublisher publisher,
    ICurrentUser currentUser,
    IClock clock)
    : ICommandHandler<CreateReservation, Result<ReservationResponse>>
{
    public async Task<Result<ReservationResponse>> HandleAsync(CreateReservation request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var loaded = await PropertyScope.LoadAsync(tenant, setup, clock, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        var scope = loaded.Value;
        if (request.Arrival < scope.Today)
        {
            return ReservationsErrors.ArrivalInThePast;
        }

        var nights = StayPricing.Nights(request.Arrival, request.Departure);
        var roomTypes = (await setup.GetRoomTypesAsync(scope.PropertyId, cancellationToken)).ToDictionary(type => type.Id.Value);
        var plans = StayPricing.Sellable(await db.RatePlans.AsNoTracking().Where(plan => plan.PropertyId == scope.PropertyId).ToListAsync(cancellationToken))
            .ToDictionary(plan => plan.Id.Value);
        var policies = await db.CancellationPolicies.AsNoTracking()
            .Where(policy => policy.PropertyId == scope.PropertyId)
            .ToDictionaryAsync(policy => policy.Id, cancellationToken);
        var baseRates = await BaseRatesAsync(scope, request, cancellationToken);

        // Price and check every line before touching the inventory (R3, R9).
        var priced = new List<(ReservationLineInput Input, RoomTypeInfo Type, RatePlan Plan, StayPrice Price)>();
        foreach (var line in request.Lines)
        {
            if (!roomTypes.TryGetValue(line.RoomTypeId, out var type))
            {
                return ReservationsErrors.RoomTypeNotFound;
            }

            if (line.Adults + line.Children > type.MaxOccupancy)
            {
                return ReservationsErrors.OccupancyExceeded;
            }

            if (!plans.TryGetValue(line.RatePlanId, out var plan))
            {
                return ReservationsErrors.RatePlanNotSellable;
            }

            var price = StayPricing.Price(plan, type.Id, nights, baseRates);
            if (price is null)
            {
                return ReservationsErrors.RateNotAvailable;
            }

            if (price.Nights.Any(night => night.Amount.Currency != scope.Settings.Currency))
            {
                return ReservationsErrors.CurrencyMismatch;
            }

            priced.Add((line, type, plan, price));
        }

        // R1: consume the inventory (optimistic concurrency, retried) before the reservation exists.
        var demand = priced
            .SelectMany(line => nights.Select(night => (line.Type.Id, night)))
            .GroupBy(key => key)
            .ToDictionary(group => group.Key, group => group.Count());
        var consumed = await inventory.ConsumeAsync(scope.PropertyId, demand, cancellationToken);
        if (consumed.IsFailure)
        {
            return consumed.Error;
        }

        var now = clock.UtcNow;
        var reservation = Reservation.Create(
            scope.TenantId,
            scope.PropertyId,
            request.Arrival,
            request.Departure,
            request.Source,
            Booker.Create(request.Booker.FirstName, request.Booker.LastName, request.Booker.Email, request.Booker.Phone, request.Booker.Language, request.Booker.VipLevel),
            request.Notes,
            scope.Settings.Currency,
            currentUser.UserId,
            now,
            reservationId => priced.Select(line => ReservationLine.Create(
                scope.TenantId,
                reservationId,
                line.Type.Id,
                line.Plan,
                policies[line.Plan.CancellationPolicyId],
                line.Input.Adults,
                line.Input.Children,
                line.Price,
                now)));
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync(cancellationToken);

        await publisher.PublishAsync(
            new ReservationCreated(
                reservation.Id.Value,
                reservation.ConfirmationNumber,
                reservation.Arrival,
                reservation.Departure,
                [.. reservation.Lines.Select(line => line.RoomTypeId.Value).Distinct()],
                GuestId: null,
                reservation.Source.ToString(),
                reservation.Booker.VipLevel > 0),
            cancellationToken);

        return ReservationResponse.From(reservation, roomTypes.ToDictionary(pair => pair.Key, pair => pair.Value.Code));
    }

    private async Task<Dictionary<(RoomTypeId, DateOnly), BuildingBlocks.Domain.Money>> BaseRatesAsync(
        PropertyScope scope,
        CreateReservation request,
        CancellationToken cancellationToken)
    {
        var rates = await db.DailyRates.AsNoTracking()
            .Where(rate => rate.PropertyId == scope.PropertyId && rate.Date >= request.Arrival && rate.Date < request.Departure)
            .Join(db.RatePlans.Where(plan => !plan.IsDerived), rate => rate.RatePlanId, plan => plan.Id, (rate, _) => rate)
            .ToListAsync(cancellationToken);
        return rates.ToDictionary(rate => (rate.RoomTypeId, rate.Date), rate => rate.Amount);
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
