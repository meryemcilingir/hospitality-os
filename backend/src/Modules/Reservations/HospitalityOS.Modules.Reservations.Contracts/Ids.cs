namespace HospitalityOS.Modules.Reservations.Contracts;

/// <summary>Identifies a reservation.</summary>
public readonly record struct ReservationId(Guid Value)
{
    /// <summary>A new time-ordered (v7) id; the timestamp comes from the injected clock.</summary>
    public static ReservationId New(DateTimeOffset now) => new(Guid.CreateVersion7(now));

    public override string ToString() => Value.ToString();
}

/// <summary>Identifies a rate plan of a property.</summary>
public readonly record struct RatePlanId(Guid Value)
{
    /// <summary>A new time-ordered (v7) id; the timestamp comes from the injected clock.</summary>
    public static RatePlanId New(DateTimeOffset now) => new(Guid.CreateVersion7(now));

    public override string ToString() => Value.ToString();
}
