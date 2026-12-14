using HospitalityOS.BuildingBlocks.Auditing;
using HospitalityOS.BuildingBlocks.Domain;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;

namespace HospitalityOS.Modules.PropertySetup.Domain.Settings;

/// <summary>The values a property is configured with (input of create and update).</summary>
internal sealed record PropertySettingsValues(
    string TimeZoneId,
    string Currency,
    TimeOnly CheckInTime,
    TimeOnly CheckOutTime,
    string DefaultLanguage,
    IReadOnlyList<string> Languages,
    bool InspectionRequired,
    bool RoomChargeAllowed,
    decimal ReversalLimit,
    int OosWarningDays = PropertySettings.DefaultOosWarningDays);

/// <summary>
/// Settings of one property (entities.md, PropertySetup): time zone, currency, check-in/out policy, languages,
/// housekeeping inspection, charge-to-room and the reversal limit (B6). One row per property, keyed by its id.
/// </summary>
/// <remarks>
/// The currency is fixed once configured: rates, folios and payments are stored in it and v1 has no multi-currency
/// (B4, task 6.8), so changing it would silently reinterpret every amount.
/// </remarks>
[Audited]
internal sealed class PropertySettings
{
    public const int LanguageMaxLength = 8;
    public const int MaxLanguages = 10;

    private PropertySettings(PropertyId propertyId, TenantId tenantId, DateTimeOffset createdAt)
    {
        PropertyId = propertyId;
        TenantId = tenantId;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        TimeZoneId = string.Empty;
        Currency = string.Empty;
        DefaultLanguage = string.Empty;
        Languages = [];
        ReversalLimit = null!;
    }

    public PropertyId PropertyId { get; private set; }

    public TenantId TenantId { get; private set; }

    /// <summary>IANA time zone id (e.g. <c>Europe/Istanbul</c>); business dates and policies are local to it.</summary>
    public string TimeZoneId { get; private set; }

    /// <summary>ISO 4217 code of every amount of the property (B4).</summary>
    public string Currency { get; private set; }

    public TimeOnly CheckInTime { get; private set; }

    public TimeOnly CheckOutTime { get; private set; }

    public string DefaultLanguage { get; private set; }

    /// <summary>Languages offered to guests; always contains <see cref="DefaultLanguage"/>.</summary>
    public string[] Languages { get; private set; }

    /// <summary>Housekeeping: a cleaned room needs a supervisor inspection before it is ready (H2).</summary>
    public bool InspectionRequired { get; private set; }

    /// <summary>Default of <see cref="OosWarningDays"/> (owner, 2026-12-15).</summary>
    public const int DefaultOosWarningDays = 7;

    /// <summary>Maintenance warns when an open-ended out-of-service period has lasted this many days (task 2.7).</summary>
    public int OosWarningDays { get; private set; } = DefaultOosWarningDays;

    /// <summary>Guests may charge to their room (B5).</summary>
    public bool RoomChargeAllowed { get; private set; }

    /// <summary>Reversals above this amount need FDM/GM (B6); in <see cref="Currency"/>.</summary>
    public Money ReversalLimit { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static PropertySettings Create(TenantId tenantId, PropertyId propertyId, PropertySettingsValues values, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(clock);
        var settings = new PropertySettings(propertyId, tenantId, clock.UtcNow);
        settings.Apply(values, currency: values.Currency);
        return settings;
    }

    /// <summary>Applies new values; returns the camelCase names of the settings that changed.</summary>
    /// <exception cref="InvalidOperationException">The currency differs from the configured one.</exception>
    public IReadOnlyList<string> Update(PropertySettingsValues values, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(clock);
        if (!string.Equals(values.Currency, Currency, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The currency of a configured property cannot change.");
        }

        var before = Snapshot();
        Apply(values, Currency);
        var after = Snapshot();
        var changed = before.Keys.Where(key => !Equals(before[key], after[key])).ToList();
        if (changed.Count > 0)
        {
            UpdatedAt = clock.UtcNow;
        }

        return changed;
    }

    /// <summary>Every setting key, for the first-configuration event.</summary>
    public IReadOnlyList<string> AllKeys() => [.. Snapshot().Keys];

    private void Apply(PropertySettingsValues values, string currency)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(values.TimeZoneId, out _))
        {
            throw new ArgumentException($"Unknown time zone '{values.TimeZoneId}'.", nameof(values));
        }

        var language = SetupText.Require(values.DefaultLanguage, LanguageMaxLength).ToLowerInvariant();
        var languages = SetupText.List([language, .. values.Languages], MaxLanguages, LanguageMaxLength)
            .Select(item => item.ToLowerInvariant())
            .ToArray();

        TimeZoneId = values.TimeZoneId;
        Currency = Money.Zero(currency).Currency;
        CheckInTime = values.CheckInTime;
        CheckOutTime = values.CheckOutTime;
        DefaultLanguage = language;
        Languages = languages;
        InspectionRequired = values.InspectionRequired;
        RoomChargeAllowed = values.RoomChargeAllowed;
        ReversalLimit = Money.Of(values.ReversalLimit, Currency);
        OosWarningDays = values.OosWarningDays;
    }

    private Dictionary<string, object?> Snapshot() => new(StringComparer.Ordinal)
    {
        ["timeZoneId"] = TimeZoneId,
        ["currency"] = Currency,
        ["checkInTime"] = CheckInTime,
        ["checkOutTime"] = CheckOutTime,
        ["defaultLanguage"] = DefaultLanguage,
        ["languages"] = string.Join(',', Languages),
        ["inspectionRequired"] = InspectionRequired,
        ["roomChargeAllowed"] = RoomChargeAllowed,
        ["reversalLimit"] = ReversalLimit?.Amount,
        ["oosWarningDays"] = OosWarningDays,
    };
}
