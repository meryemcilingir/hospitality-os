using HospitalityOS.BuildingBlocks.Auditing;
using HospitalityOS.BuildingBlocks.Domain;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Reservations.Contracts;

namespace HospitalityOS.Modules.Reservations.Domain.Rates;

/// <summary>What a rate includes.</summary>
internal enum MealPlan
{
    RoomOnly,
    BedAndBreakfast,
    HalfBoard,
    FullBoard,
}

/// <summary>How a derived plan's price follows its base plan (v0.1: percent off only, release-scope.md).</summary>
internal enum RateDerivation
{
    PercentOff,
}

/// <summary>
/// A rate plan (entities.md, Reservations). v0.1 has one <b>base</b> plan per property — the BAR, whose daily rates are
/// edited per room type × date — and any number of plans <b>derived</b> from it by a percentage off (release-scope.md).
/// A derived plan has no daily rates of its own: its nightly price is the base rate × (1 − percent / 100), rounded
/// half away from zero to 4 decimals (<see cref="Money.Multiply"/>).
/// </summary>
[Audited]
internal sealed class RatePlan
{
    public const int CodeMaxLength = 10;
    public const int NameMaxLength = 100;

    private RatePlan(RatePlanId id, TenantId tenantId, PropertyId propertyId, bool isDerived, RatePlanId? parentRatePlanId, DateTimeOffset createdAt)
    {
        Id = id;
        TenantId = tenantId;
        PropertyId = propertyId;
        IsDerived = isDerived;
        ParentRatePlanId = parentRatePlanId;
        IsActive = true;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        Code = string.Empty;
        Name = string.Empty;
    }

    public RatePlanId Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public string Code { get; private set; }

    public string Name { get; private set; }

    public MealPlan MealPlan { get; private set; }

    public Guid CancellationPolicyId { get; private set; }

    public bool IsDerived { get; private set; }

    public RatePlanId? ParentRatePlanId { get; private set; }

    public RateDerivation? Derivation { get; private set; }

    /// <summary>Percent off the base plan, 0 &lt; value &lt; 100 (two decimals); <see langword="null"/> for the base plan.</summary>
    public decimal? DerivationValue { get; private set; }

    /// <summary>Inactive plans are not sold; derived plans of an inactive base plan are not sold either.</summary>
    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static RatePlan CreateBase(TenantId tenantId, PropertyId propertyId, string code, string name, MealPlan mealPlan, Guid cancellationPolicyId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var plan = new RatePlan(RatePlanId.New(clock.UtcNow), tenantId, propertyId, isDerived: false, parentRatePlanId: null, clock.UtcNow);
        plan.Apply(code, name, mealPlan, cancellationPolicyId, percentOff: null, isActive: true);
        return plan;
    }

    public static RatePlan CreateDerived(
        TenantId tenantId,
        PropertyId propertyId,
        RatePlan parent,
        string code,
        string name,
        MealPlan mealPlan,
        Guid cancellationPolicyId,
        decimal percentOff,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(clock);
        if (parent.IsDerived || parent.PropertyId != propertyId)
        {
            throw new ArgumentException("A derived plan derives from the base plan of the same property.", nameof(parent));
        }

        var plan = new RatePlan(RatePlanId.New(clock.UtcNow), tenantId, propertyId, isDerived: true, parent.Id, clock.UtcNow)
        {
            Derivation = RateDerivation.PercentOff,
        };
        plan.Apply(code, name, mealPlan, cancellationPolicyId, percentOff, isActive: true);
        return plan;
    }

    /// <summary>Changes everything but the base/derived structure; <paramref name="percentOff"/> is ignored for the base plan.</summary>
    public void Update(string code, string name, MealPlan mealPlan, Guid cancellationPolicyId, decimal? percentOff, bool isActive, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        Apply(code, name, mealPlan, cancellationPolicyId, IsDerived ? percentOff : null, isActive);
        UpdatedAt = clock.UtcNow;
    }

    /// <summary>The nightly price of this plan given its base plan's daily rate (rule: release-scope.md, percent off).</summary>
    public Money PriceFrom(Money baseRate)
    {
        ArgumentNullException.ThrowIfNull(baseRate);
        return IsDerived ? baseRate.Multiply(1m - (DerivationValue!.Value / 100m)) : baseRate;
    }

    public static string NormalizeCode(string code) => RateText.Require(code, CodeMaxLength).ToUpperInvariant();

    public static bool IsValidPercentOff(decimal? value) => value is > 0m and < 100m && decimal.Round(value.Value, 2) == value.Value;

    private void Apply(string code, string name, MealPlan mealPlan, Guid cancellationPolicyId, decimal? percentOff, bool isActive)
    {
        if (cancellationPolicyId == Guid.Empty || !Enum.IsDefined(mealPlan))
        {
            throw new ArgumentException("A rate plan has a meal plan and a cancellation policy.", nameof(cancellationPolicyId));
        }

        if (IsDerived != (percentOff is not null) || (IsDerived && !IsValidPercentOff(percentOff)))
        {
            throw new ArgumentException("Derived plans take 0 < percent off < 100 (two decimals); the base plan takes none.", nameof(percentOff));
        }

        Code = NormalizeCode(code);
        Name = RateText.Require(name, NameMaxLength);
        MealPlan = mealPlan;
        CancellationPolicyId = cancellationPolicyId;
        DerivationValue = percentOff;
        IsActive = isActive;
    }
}
