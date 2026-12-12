using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Authorization;

/// <summary>
/// Startup check (task 0.7): every endpoint declares exactly one permission (<see cref="EndpointAccess.RequirePermission"/>)
/// or an explicit exemption with a reason — never neither, never both. There are no "authenticated only" business
/// endpoints (CLAUDE.md §5).
/// </summary>
public static class EndpointPermissionVerifier
{
    /// <summary>One line per offending endpoint; empty when every endpoint complies.</summary>
    public static IReadOnlyList<string> FindViolations(IEnumerable<Endpoint> endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var violations = new List<string>();
        foreach (var endpoint in endpoints)
        {
            var permissions = endpoint.Metadata.GetOrderedMetadata<PermissionMetadata>().Count;
            var exemptions = endpoint.Metadata.GetOrderedMetadata<PermissionExemptionMetadata>().Count;
            var problem = (permissions, exemptions) switch
            {
                (1, 0) or (0, 1) => null,
                (0, 0) => "declares no permission",
                ( > 1, _) => "declares more than one permission",
                _ => "declares a permission and an exemption",
            };

            if (problem is not null)
            {
                violations.Add($"{Describe(endpoint)} {problem}");
            }
        }

        return violations;
    }

    /// <summary>Throws at startup when an endpoint mapped on <paramref name="app"/> breaks the rule (fail closed).</summary>
    public static void VerifyEndpointPermissions(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var endpoints = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints);
        var violations = FindViolations(endpoints);
        if (violations.Count > 0)
        {
            throw new InvalidOperationException(
                "Every endpoint must declare exactly one permission (RequirePermission) or an exemption:" +
                Environment.NewLine + string.Join(Environment.NewLine, violations));
        }
    }

    private static string Describe(Endpoint endpoint)
    {
        var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods;
        var route = (endpoint as RouteEndpoint)?.RoutePattern.RawText ?? endpoint.DisplayName ?? "(unnamed)";
        return methods is { Count: > 0 } ? $"{string.Join(',', methods)} {route}" : route;
    }
}
