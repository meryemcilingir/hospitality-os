using System.Security.Claims;
using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Tenancy;

public enum TenantClaimsOutcome
{
    /// <summary>One valid <c>tid</c> and at most one valid <c>pid</c>.</summary>
    Resolved,

    /// <summary>Anonymous, or authenticated without <c>tid</c> (sign-in flow, platform admin).</summary>
    Missing,

    /// <summary>Malformed, empty or duplicated <c>tid</c>/<c>pid</c>: never issued by us, treated as missing.</summary>
    Invalid,
}

/// <summary>
/// Reads the tenant and active property from an authenticated principal — the only source of tenant context for
/// staff (multi-tenancy.md §3). Shared by the HTTP middleware and the realtime hub (T3), so both apply the same rules.
/// </summary>
public static class TenantClaims
{
    public static TenantClaimsOutcome TryResolve(ClaimsPrincipal user, out TenantId tenantId, out PropertyId? propertyId)
    {
        ArgumentNullException.ThrowIfNull(user);
        tenantId = default;
        propertyId = null;

        if (user.Identity?.IsAuthenticated != true)
        {
            return TenantClaimsOutcome.Missing;
        }

        var tenantClaims = user.FindAll(TenantClaimTypes.TenantId).ToList();
        if (tenantClaims.Count == 0)
        {
            return TenantClaimsOutcome.Missing;
        }

        var propertyClaims = user.FindAll(TenantClaimTypes.PropertyId).ToList();
        if (tenantClaims.Count > 1 || propertyClaims.Count > 1
            || !TryParseId(tenantClaims[0].Value, out var tenantGuid)
            || (propertyClaims.Count == 1 && !TryParseId(propertyClaims[0].Value, out _)))
        {
            return TenantClaimsOutcome.Invalid;
        }

        tenantId = new TenantId(tenantGuid);
        if (propertyClaims.Count == 1)
        {
            propertyId = new PropertyId(Guid.Parse(propertyClaims[0].Value));
        }

        return TenantClaimsOutcome.Resolved;
    }

    private static bool TryParseId(string value, out Guid id) => Guid.TryParse(value, out id) && id != Guid.Empty;
}
