using FluentValidation;
using HospitalityOS.BuildingBlocks.Api;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.PropertySetup.Contracts.IntegrationEvents;
using HospitalityOS.Modules.PropertySetup.Domain.Settings;
using HospitalityOS.Modules.PropertySetup.Features.Common;
using HospitalityOS.Modules.PropertySetup.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.PropertySetup.Features.Settings;

/// <summary>
/// Configures the current property (first call) or changes its settings. The currency is fixed after the first
/// configuration (<c>property.currency_locked</c>). Publishes <c>property.settings-changed</c> with the changed keys.
/// </summary>
/// <remarks><c>ReversalLimit</c>: Amount in the property currency, e.g. <c>"250.00"</c> (B6). <c>OosWarningDays</c>
/// (additive, task 2.7): days after which an open-ended out-of-service period is reported; omitted = unchanged (7 at first).</remarks>
internal sealed record ConfigurePropertySettings(
    string TimeZoneId,
    string Currency,
    TimeOnly CheckInTime,
    TimeOnly CheckOutTime,
    string DefaultLanguage,
    IReadOnlyList<string>? Languages,
    bool InspectionRequired,
    bool RoomChargeAllowed,
    string ReversalLimit,
    int? OosWarningDays = null) : ICommand<Result<PropertySettingsResponse>>;

internal sealed class ConfigurePropertySettingsValidator : AbstractValidator<ConfigurePropertySettings>
{
    public ConfigurePropertySettingsValidator()
    {
        RuleFor(request => request.TimeZoneId)
            .NotEmpty()
            .Must(id => id is not null && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) && zone.HasIanaId)
            .WithMessage("Must be an IANA time zone id, e.g. Europe/Istanbul.");
        RuleFor(request => request.Currency).Must(MoneyDto.IsCurrency).WithMessage("Must be a three-letter ISO 4217 code.");
        RuleFor(request => request.DefaultLanguage).Language();
        RuleForEach(request => request.Languages).Language();
        RuleFor(request => request.Languages).TextList(PropertySettings.MaxLanguages - 1, PropertySettings.LanguageMaxLength);
        RuleFor(request => request.ReversalLimit).NonNegativeAmount();
        RuleFor(request => request.OosWarningDays).InclusiveBetween(1, 365).When(request => request.OosWarningDays is not null);
    }
}

internal static class LanguageRule
{
    /// <summary>A BCP 47 language tag such as <c>en</c>, <c>tr</c> or <c>pt-BR</c>.</summary>
    public static IRuleBuilderOptions<T, string> Language<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Matches("^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,4})?$").WithMessage("Must be a language tag such as 'en' or 'pt-BR'.");
}

internal sealed class ConfigurePropertySettingsHandler(
    PropertySetupDbContext db,
    ITenantContext tenant,
    IIntegrationEventPublisher publisher,
    IClock clock)
    : ICommandHandler<ConfigurePropertySettings, Result<PropertySettingsResponse>>
{
    public async Task<Result<PropertySettingsResponse>> HandleAsync(ConfigurePropertySettings request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        _ = MoneyDto.TryParseAmount(request.ReversalLimit, out var reversalLimit);
        var values = new PropertySettingsValues(
            request.TimeZoneId,
            request.Currency,
            request.CheckInTime,
            request.CheckOutTime,
            request.DefaultLanguage,
            request.Languages ?? [],
            request.InspectionRequired,
            request.RoomChargeAllowed,
            reversalLimit);

        var settings = await db.Settings.SingleOrDefaultAsync(candidate => candidate.PropertyId == propertyId, cancellationToken);
        values = values with { OosWarningDays = request.OosWarningDays ?? settings?.OosWarningDays ?? PropertySettings.DefaultOosWarningDays };
        IReadOnlyList<string> changed;
        if (settings is null)
        {
            settings = PropertySettings.Create(tenant.RequireTenantId(), propertyId, values, clock);
            db.Settings.Add(settings);
            changed = settings.AllKeys();
        }
        else
        {
            if (!string.Equals(settings.Currency, request.Currency, StringComparison.OrdinalIgnoreCase))
            {
                return PropertySetupErrors.CurrencyLocked;
            }

            changed = settings.Update(values, clock);
        }

        await db.SaveChangesAsync(cancellationToken);
        if (changed.Count > 0)
        {
            await publisher.PublishAsync(new PropertySettingsChanged(changed, settings.TimeZoneId), cancellationToken);
        }

        return PropertySettingsResponse.From(settings);
    }
}

internal static class ConfigurePropertySettingsEndpoint
{
    /// <summary><c>PUT /api/property-settings</c>: 200 with the settings; 400, 403, 422 <c>property.currency_locked</c>.</summary>
    public static void Map(IEndpointRouteBuilder settings) =>
        settings.MapPut(
                string.Empty,
                async (ConfigurePropertySettings request, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(request, cancellationToken)).ToHttpResult())
            .WithName("ConfigurePropertySettings")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.PropertySetup.Manage);
}
