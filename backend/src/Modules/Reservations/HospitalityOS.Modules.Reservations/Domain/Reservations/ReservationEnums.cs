namespace HospitalityOS.Modules.Reservations.Domain.Reservations;

/// <summary>Lifecycle of a reservation (entities.md). v0.1 creates <see cref="Confirmed"/> only; the rest follow in 1.6–1.12.</summary>
internal enum ReservationStatus
{
    Confirmed,
    Cancelled,
    NoShow,
    InHouse,
    CheckedOut,
}

/// <summary>Where the booking came from. <see cref="WalkIn"/> is created only by the walk-in command (F3, task 1.9).</summary>
internal enum ReservationSource
{
    Direct,
    Phone,
    WalkIn,
    Ota,
}
