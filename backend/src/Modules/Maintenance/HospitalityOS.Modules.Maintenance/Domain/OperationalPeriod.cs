using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.Maintenance.Contracts;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.Maintenance.Domain;

/// <summary>
/// The operational dimension of a room over time (entities.md: RoomOperationalStatus): out of order or out of service for
/// the nights <c>[From, To)</c>. OOO needs an end (it reduces inventory, M1); OOS may stay open until returned (owner,
/// 2026-12-13). Periods of one room never overlap (database <c>EXCLUDE</c>). Returning early ends it (M5).
/// </summary>
internal sealed class OperationalPeriod
{
    public const int ReasonMaxLength = 200;

    /// <summary>OOO periods are limited to the inventory horizon (730 nights).</summary>
    public const int MaxNights = 730;

    private OperationalPeriod()
    {
        Reason = string.Empty;
    }

    public Guid Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public RoomId RoomId { get; private set; }

    public RoomOperationalState State { get; private set; }

    public DateOnly From { get; private set; }

    public DateOnly? To { get; private set; }

    public string Reason { get; private set; }

    public Guid? WorkOrderId { get; private set; }

    public UserId? CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ReturnedAt { get; private set; }

    public UserId? ReturnedBy { get; private set; }

    public bool IsReturned => ReturnedAt is not null;

    /// <summary>When the "out of service for a long time" warning was raised (once per period, task 2.7).</summary>
    public DateTimeOffset? ProlongedWarnedAt { get; private set; }

    /// <summary>Open-ended out-of-service for at least <paramref name="thresholdDays"/> days on <paramref name="today"/>, not warned yet.</summary>
    public bool IsProlonged(DateOnly today, int thresholdDays) =>
        State == RoomOperationalState.OutOfService && To is null && !IsReturned && ProlongedWarnedAt is null
        && today.DayNumber - From.DayNumber >= thresholdDays;

    public void MarkProlongedWarned(DateTimeOffset now) => ProlongedWarnedAt = now;

    public static OperationalPeriod Start(
        TenantId tenantId,
        PropertyId propertyId,
        RoomId roomId,
        RoomOperationalState state,
        DateOnly from,
        DateOnly? to,
        string reason,
        Guid? workOrderId,
        UserId? by,
        DateTimeOffset now)
    {
        if (state == RoomOperationalState.InService || (to is null && state == RoomOperationalState.OutOfOrder) || (to is { } end && end <= from))
        {
            throw new ArgumentException("A period is OOO with an end after its start, or OOS (end optional).", nameof(state));
        }

        return new()
        {
            Id = Guid.CreateVersion7(now),
            TenantId = tenantId,
            PropertyId = propertyId,
            RoomId = roomId,
            State = state,
            From = from,
            To = to,
            Reason = reason,
            WorkOrderId = workOrderId,
            CreatedBy = by,
            CreatedAt = now,
        };
    }

    public bool Covers(DateOnly date) => From <= date && (To is null || date < To);

    /// <summary>
    /// M5: back in service from <paramref name="date"/> on (the business date). Returns the former end. A period that had
    /// not started yet ends where it began (no night left).
    /// </summary>
    public DateOnly? ReturnToService(DateOnly date, UserId? by, DateTimeOffset now)
    {
        if (IsReturned)
        {
            throw new InvalidOperationException("The period was already returned to service.");
        }

        var formerEnd = To;
        To = date < From ? From : (To is { } end && end < date ? end : date);
        ReturnedAt = now;
        ReturnedBy = by;
        return formerEnd;
    }
}
