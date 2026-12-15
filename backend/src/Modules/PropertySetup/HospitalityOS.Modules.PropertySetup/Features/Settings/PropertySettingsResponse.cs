using HospitalityOS.BuildingBlocks.Api;
using HospitalityOS.Modules.PropertySetup.Domain.Settings;

namespace HospitalityOS.Modules.PropertySetup.Features.Settings;

/// <summary>The settings of the current property.</summary>
internal sealed record PropertySettingsResponse(
    Guid PropertyId,
    string TimeZoneId,
    string Currency,
    TimeOnly CheckInTime,
    TimeOnly CheckOutTime,
    string DefaultLanguage,
    IReadOnlyList<string> Languages,
    bool InspectionRequired,
    bool RoomChargeAllowed,
    MoneyDto ReversalLimit,
    int OosWarningDays)
{
    public static PropertySettingsResponse From(PropertySettings settings) => new(
        settings.PropertyId.Value,
        settings.TimeZoneId,
        settings.Currency,
        settings.CheckInTime,
        settings.CheckOutTime,
        settings.DefaultLanguage,
        settings.Languages,
        settings.InspectionRequired,
        settings.RoomChargeAllowed,
        MoneyDto.From(settings.ReversalLimit),
        settings.OosWarningDays);
}
