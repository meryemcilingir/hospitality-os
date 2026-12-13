using HospitalityOS.BuildingBlocks.Api;
using HospitalityOS.Modules.Reservations.Domain.Rates;
using HospitalityOS.Modules.Reservations.Domain.Reservations;

namespace HospitalityOS.Modules.Reservations.Features.CreateReservation;

/// <remarks><c>version</c> is the row version (<c>xmin</c>): send it back to modify (409 when stale).</remarks>
internal sealed record ReservationResponse(
    Guid Id,
    string ConfirmationNumber,
    ReservationStatus Status,
    DateOnly Arrival,
    DateOnly Departure,
    ReservationSource Source,
    BookerDto Booker,
    string? Notes,
    MoneyDto Total,
    MoneyDto? CancellationPenalty,
    DateTimeOffset CreatedAt,
    uint Version,
    IReadOnlyList<ReservationLineResponse> Lines)
{
    public static ReservationResponse From(Reservation reservation, IReadOnlyDictionary<Guid, string> roomTypeCodes)
    {
        ArgumentNullException.ThrowIfNull(reservation);
        return new(
            reservation.Id.Value,
            reservation.ConfirmationNumber,
            reservation.Status,
            reservation.Arrival,
            reservation.Departure,
            reservation.Source,
            new BookerDto(
                reservation.Booker.FirstName,
                reservation.Booker.LastName,
                reservation.Booker.Email,
                reservation.Booker.Phone,
                reservation.Booker.Language,
                reservation.Booker.VipLevel),
            reservation.Notes,
            MoneyDto.From(reservation.Total),
            reservation.CancellationPenalty is { } penalty ? MoneyDto.From(BuildingBlocks.Domain.Money.Of(penalty, reservation.Currency)) : null,
            reservation.CreatedAt,
            reservation.RowVersion,
            [
                .. reservation.Lines.Select(line => new ReservationLineResponse(
                    line.Id,
                    line.RoomTypeId.Value,
                    roomTypeCodes.TryGetValue(line.RoomTypeId.Value, out var code) ? code : null,
                    line.RatePlanId.Value,
                    line.RatePlanCode,
                    line.RatePlanName,
                    line.MealPlan,
                    line.Adults,
                    line.Children,
                    new CancellationPolicySnapshotDto(
                        line.Policy.Code,
                        line.Policy.Name,
                        line.Policy.FreeUntilHoursBeforeArrival,
                        line.Policy.PenaltyType,
                        line.Policy.PenaltyValue),
                    MoneyDto.From(line.Total),
                    [.. line.Nights.OrderBy(night => night.Date).Select(night => new NightDto(night.Date, MoneyDto.From(night.Amount)))])),
            ]);
    }
}

/// <summary>The booker as given at booking (personal data, v0.1 "basic profile on reservation").</summary>
internal sealed record BookerDto(string FirstName, string LastName, string? Email, string? Phone, string Language, int VipLevel);

internal sealed record ReservationLineResponse(
    Guid Id,
    Guid RoomTypeId,
    string? RoomTypeCode,
    Guid RatePlanId,
    string RatePlanCode,
    string RatePlanName,
    MealPlan MealPlan,
    int Adults,
    int Children,
    CancellationPolicySnapshotDto CancellationPolicy,
    MoneyDto Total,
    IReadOnlyList<NightDto> Nights);

internal sealed record CancellationPolicySnapshotDto(string Code, string Name, int FreeUntilHoursBeforeArrival, PenaltyType PenaltyType, decimal PenaltyValue);

internal sealed record NightDto(DateOnly Date, MoneyDto Amount);
