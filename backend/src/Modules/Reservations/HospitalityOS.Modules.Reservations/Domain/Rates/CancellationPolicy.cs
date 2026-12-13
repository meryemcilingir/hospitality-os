using HospitalityOS.BuildingBlocks.Auditing;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;

namespace HospitalityOS.Modules.Reservations.Domain.Rates;

/// <summary>How a late cancellation or a no-show is charged (entities.md, Reservations; R4, F10).</summary>
internal enum PenaltyType
{
    /// <summary>The price of the first night.</summary>
    FirstNight,

    /// <summary><c>PenaltyValue</c> percent (0–100) of the total price.</summary>
    Percent,

    /// <summary><c>PenaltyValue</c> in the property currency.</summary>
    Fixed,
}

/// <summary>The values of a cancellation policy (input of create and update).</summary>
internal sealed record CancellationPolicyValues(string Code, string Name, int FreeUntilHoursBeforeArrival, PenaltyType PenaltyType, decimal PenaltyValue);

/// <summary>
/// Free cancellation until <see cref="FreeUntilHoursBeforeArrival"/> hours before arrival (property check-in time),
/// then the penalty. Reservations copy it at booking (R3): changing a policy never changes existing reservations.
/// </summary>
[Audited]
internal sealed class CancellationPolicy
{
    public const int CodeMaxLength = 10;
    public const int NameMaxLength = 100;
    public const int MaxFreeHours = 24 * 60;

    private CancellationPolicy(Guid id, TenantId tenantId, PropertyId propertyId, DateTimeOffset createdAt)
    {
        Id = id;
        TenantId = tenantId;
        PropertyId = propertyId;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        Code = string.Empty;
        Name = string.Empty;
    }

    public Guid Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public string Code { get; private set; }

    public string Name { get; private set; }

    public int FreeUntilHoursBeforeArrival { get; private set; }

    public PenaltyType PenaltyType { get; private set; }

    /// <summary>Percent for <see cref="PenaltyType.Percent"/>, amount in the property currency for <see cref="PenaltyType.Fixed"/>, 0 for first night.</summary>
    public decimal PenaltyValue { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static CancellationPolicy Create(TenantId tenantId, PropertyId propertyId, CancellationPolicyValues values, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var policy = new CancellationPolicy(Guid.CreateVersion7(clock.UtcNow), tenantId, propertyId, clock.UtcNow);
        policy.Apply(values);
        return policy;
    }

    public void Update(CancellationPolicyValues values, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        Apply(values);
        UpdatedAt = clock.UtcNow;
    }

    public static string NormalizeCode(string code) => RateText.Require(code, CodeMaxLength).ToUpperInvariant();

    /// <summary>Whether <paramref name="type"/> accepts <paramref name="value"/>: percent in (0, 100], fixed &gt; 0, first night 0.</summary>
    public static bool IsValidPenalty(PenaltyType type, decimal value) => type switch
    {
        PenaltyType.FirstNight => value == 0m,
        PenaltyType.Percent => value is > 0m and <= 100m && decimal.Round(value, 2) == value,
        PenaltyType.Fixed => value > 0m && decimal.Round(value, 4) == value,
        _ => false,
    };

    private void Apply(CancellationPolicyValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.FreeUntilHoursBeforeArrival is < 0 or > MaxFreeHours || !IsValidPenalty(values.PenaltyType, values.PenaltyValue))
        {
            throw new ArgumentException("Invalid free period or penalty.", nameof(values));
        }

        Code = NormalizeCode(values.Code);
        Name = RateText.Require(values.Name, NameMaxLength);
        FreeUntilHoursBeforeArrival = values.FreeUntilHoursBeforeArrival;
        PenaltyType = values.PenaltyType;
        PenaltyValue = values.PenaltyValue;
    }
}
