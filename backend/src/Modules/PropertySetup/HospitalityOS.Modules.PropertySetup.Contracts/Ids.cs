namespace HospitalityOS.Modules.PropertySetup.Contracts;

/// <summary>Identifies a room type of a property. Other modules (Reservations, Housekeeping) reference it.</summary>
public readonly record struct RoomTypeId(Guid Value)
{
    /// <summary>A new time-ordered (v7) id; the timestamp comes from the injected clock.</summary>
    public static RoomTypeId New(DateTimeOffset now) => new(Guid.CreateVersion7(now));

    public override string ToString() => Value.ToString();
}

/// <summary>Identifies a physical room of a property.</summary>
public readonly record struct RoomId(Guid Value)
{
    /// <summary>A new time-ordered (v7) id; the timestamp comes from the injected clock.</summary>
    public static RoomId New(DateTimeOffset now) => new(Guid.CreateVersion7(now));

    public override string ToString() => Value.ToString();
}

/// <summary>Identifies a floor of a property.</summary>
public readonly record struct FloorId(Guid Value)
{
    /// <summary>A new time-ordered (v7) id; the timestamp comes from the injected clock.</summary>
    public static FloorId New(DateTimeOffset now) => new(Guid.CreateVersion7(now));

    public override string ToString() => Value.ToString();
}
