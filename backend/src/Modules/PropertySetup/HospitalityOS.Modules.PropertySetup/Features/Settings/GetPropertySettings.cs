using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Features.Common;
using HospitalityOS.Modules.PropertySetup.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.PropertySetup.Features.Settings;

/// <summary>The settings of the property selected in the session.</summary>
internal sealed record GetPropertySettings : IQuery<Result<PropertySettingsResponse>>;

internal sealed class GetPropertySettingsHandler(PropertySetupDbContext db, ITenantContext tenant)
    : IQueryHandler<GetPropertySettings, Result<PropertySettingsResponse>>
{
    public async Task<Result<PropertySettingsResponse>> HandleAsync(GetPropertySettings request, CancellationToken cancellationToken)
    {
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var settings = await db.Settings.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.PropertyId == propertyId, cancellationToken);
        return settings is null ? PropertySetupErrors.SettingsNotConfigured : PropertySettingsResponse.From(settings);
    }
}

internal static class GetPropertySettingsEndpoint
{
    /// <summary><c>GET /api/property-settings</c>: 200, or 404 <c>property.settings_not_configured</c>.</summary>
    public static void Map(IEndpointRouteBuilder settings) =>
        settings.MapGet(
                string.Empty,
                async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new GetPropertySettings(), cancellationToken)).ToHttpResult())
            .WithName("GetPropertySettings")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequirePermission(Permissions.PropertySetup.Manage);
}
