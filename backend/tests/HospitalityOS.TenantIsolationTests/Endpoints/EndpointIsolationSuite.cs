using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.IntegrationTests;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

namespace HospitalityOS.TenantIsolationTests.Endpoints;

/// <summary>Where a request to A's API carries B's ids.</summary>
internal enum ForeignReference
{
    /// <summary>Nothing to point at B (e.g. a list of A's own data): only the leak and write checks apply.</summary>
    None,

    /// <summary>B's ids in the request body: the request must not succeed.</summary>
    Body,

    /// <summary>B's ids in the route: the answer must be 403 or 404.</summary>
    Route,
}

internal sealed record EndpointCase(string Method, string Route, string Access, ForeignReference Foreign, int Status, IReadOnlyList<string> Violations)
{
    public override string ToString() => $"{Method} {Route}";
}

internal sealed record IsolationReport(IReadOnlyList<EndpointCase> Cases)
{
    public IEnumerable<string> Violations => Cases.SelectMany(item => item.Violations.Select(violation => $"{item}: {violation}"));

    public string ToMarkdown()
    {
        var text = new StringBuilder();
        text.AppendLine("### Tenant isolation suite");
        text.AppendLine();
        text.AppendLine(CultureInfo.InvariantCulture, $"**{Cases.Count} endpoint calls** checked with tenant A's credentials against tenant B's resources — "
            + $"{Cases.Count(item => item.Foreign == ForeignReference.Route)} with B's ids in the route, "
            + $"{Cases.Count(item => item.Foreign == ForeignReference.Body)} in the body, "
            + $"{Cases.Count(item => item.Foreign == ForeignReference.None)} without a foreign reference; "
            + $"{Violations.Count()} violations.");
        text.AppendLine();
        text.AppendLine("| Endpoint | Access | B's ids | Status | Result |");
        text.AppendLine("|---|---|---|---|---|");
        foreach (var item in Cases.OrderBy(item => item.Route, StringComparer.Ordinal).ThenBy(item => item.Method, StringComparer.Ordinal))
        {
            var result = item.Violations.Count == 0 ? "isolated" : string.Join("; ", item.Violations);
            text.AppendLine(CultureInfo.InvariantCulture, $"| `{item.Method} {item.Route}` | {item.Access} | {item.Foreign} | {item.Status} | {result} |");
        }

        return text.ToString();
    }
}

/// <summary>
/// The endpoint isolation suite (multi-tenancy.md §7, task 0.10): every endpoint is called with A's real session
/// (login + property selection, refresh cookie, idempotency key) and B's ids wherever the request can carry ids.
/// A call violates isolation when it answers 5xx, shows any of B's markers, succeeds with B's ids, or changes any of
/// B's rows. Endpoints are taken from the API's endpoint data source, so a new endpoint is covered without opting in.
/// </summary>
internal static class EndpointIsolationSuite
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    public static async Task<IsolationReport> RunAsync(
        ApiFactory api,
        PostgresFixture database,
        IsolationSeed seed,
        IEnumerable<RouteEndpoint> endpoints,
        CancellationToken cancellationToken)
    {
        using var client = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = TestTokens.BaseAddress, HandleCookies = false });
        var cases = new List<EndpointCase>();

        foreach (var endpoint in endpoints)
        {
            foreach (var method in MethodsOf(endpoint))
            {
                cases.Add(await CheckAsync(client, database, seed, endpoint, method, cancellationToken));
            }
        }

        return new IsolationReport(cases);
    }

    private static async Task<EndpointCase> CheckAsync(
        HttpClient client,
        PostgresFixture database,
        IsolationSeed seed,
        RouteEndpoint endpoint,
        string method,
        CancellationToken cancellationToken)
    {
        var route = endpoint.RoutePattern.RawText ?? endpoint.DisplayName ?? "(unnamed)";
        var access = Access(endpoint);
        var violations = new List<string>();

        var (path, unresolved) = BuildPath(endpoint.RoutePattern, seed);
        if (unresolved is not null)
        {
            violations.Add($"route parameter '{unresolved}' has no resource of tenant B in IsolationSeed — add one so the endpoint can be tested");
            return new EndpointCase(method, route, access, ForeignReference.Route, 0, violations);
        }

        var (body, bodyIsForeign) = BuildBody(endpoint.Metadata.GetMetadata<IAcceptsMetadata>()?.RequestType, seed);
        var foreign = endpoint.RoutePattern.Parameters.Count > 0 ? ForeignReference.Route
            : bodyIsForeign ? ForeignReference.Body
            : ForeignReference.None;

        var session = await SignInAsAAsync(client, seed, cancellationToken);
        var before = await ForeignDataChecksum.ComputeAsync(database, seed, cancellationToken);

        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        request.Headers.Add("Cookie", $"hos_refresh={session.RefreshToken}");
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: _json);
        }

        using var response = await client.SendAsync(request, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        var after = await ForeignDataChecksum.ComputeAsync(database, seed, cancellationToken);
        var status = (int)response.StatusCode;

        if (status >= 500)
        {
            violations.Add($"answered {status}");
        }

        var leaked = seed.ForeignMarkers.Where(marker => content.Contains(marker, StringComparison.OrdinalIgnoreCase)).ToList();
        if (leaked.Count > 0)
        {
            violations.Add($"response contains tenant B data ({leaked.Count} marker(s))");
        }

        if (foreign == ForeignReference.Route && status is not (403 or 404))
        {
            violations.Add($"B's id in the route answered {status} instead of 403/404");
        }

        if (foreign == ForeignReference.Body && response.IsSuccessStatusCode)
        {
            violations.Add($"B's ids in the body answered {status} (success)");
        }

        if (before != after)
        {
            violations.Add("tenant B's data changed");
        }

        return new EndpointCase(method, route, access, foreign, status, violations);
    }

    /// <summary>The endpoint's HTTP methods; an endpoint open to every method (health, SignalR) is tried with GET and POST.</summary>
    internal static IReadOnlyList<string> MethodsOf(RouteEndpoint endpoint) =>
        endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods is { Count: > 0 } methods ? [.. methods] : [HttpMethods.Get, HttpMethods.Post];

    private static string Access(RouteEndpoint endpoint) =>
        endpoint.Metadata.GetMetadata<PermissionMetadata>()?.Permission
        ?? (endpoint.Metadata.GetMetadata<PermissionExemptionMetadata>() is not null ? "exempt" : "fallback");

    private static (string Path, string? Unresolved) BuildPath(RoutePattern pattern, IsolationSeed seed)
    {
        var path = new StringBuilder();
        string? previousLiteral = null;
        foreach (var segment in pattern.PathSegments)
        {
            path.Append('/');
            foreach (var part in segment.Parts)
            {
                switch (part)
                {
                    case RoutePatternLiteralPart literal:
                        path.Append(literal.Content);
                        previousLiteral = literal.Content;
                        break;
                    case RoutePatternParameterPart parameter:
                        var value = seed.ForeignId(parameter.Name, previousLiteral);
                        if (value is null)
                        {
                            return (string.Empty, parameter.Name);
                        }

                        path.Append(value);
                        break;
                    case RoutePatternSeparatorPart separator:
                        path.Append(separator.Content);
                        break;
                }
            }
        }

        return (path.Length == 0 ? "/" : path.ToString(), null);
    }

    /// <summary>A JSON body for the endpoint's request type: B's ids in reference properties, harmless values elsewhere.</summary>
    private static (JsonObject? Body, bool IsForeign) BuildBody(Type? requestType, IsolationSeed seed)
    {
        if (requestType is null || requestType.IsPrimitive || requestType == typeof(string))
        {
            return (null, false);
        }

        var body = new JsonObject();
        var foreign = false;
        foreach (var property in requestType.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(property => property.CanRead))
        {
            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            var name = JsonNamingPolicy.CamelCase.ConvertName(property.Name);
            if (type == typeof(Guid))
            {
                var id = seed.ForeignBodyId(property.Name);
                foreign |= id is not null;
                body[name] = (id ?? Guid.CreateVersion7()).ToString();
            }
            else
            {
                body[name] = type switch
                {
                    // Short and alphanumeric, so it passes typical field validation (codes, room numbers) and the request reaches
                    // the handler that must isolate the tenants; a 400 from validation would prove nothing.
                    _ when type == typeof(string) => "Probe1",
                    _ when type == typeof(bool) => false,
                    _ when type == typeof(int) || type == typeof(long) || type == typeof(decimal) || type == typeof(double) => 1,
                    _ when type == typeof(DateOnly) => DateOnly.FromDateTime(DateTime.UtcNow).ToString("O", CultureInfo.InvariantCulture),
                    _ when type == typeof(DateTimeOffset) || type == typeof(DateTime) => DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                    _ when type.IsEnum => Enum.GetNames(type).FirstOrDefault(),
                    _ => null,
                };
            }
        }

        return (body, foreign);
    }

    /// <summary>A fresh session of A's user in A's property, through the real sign-in endpoints.</summary>
    private static async Task<(string AccessToken, string RefreshToken)> SignInAsAAsync(HttpClient client, IsolationSeed seed, CancellationToken cancellationToken)
    {
        using var login = await client.PostAsJsonAsync("/api/sessions", new { email = seed.UserA.Email, password = seed.UserA.Password }, cancellationToken);
        login.EnsureSuccessStatusCode();
        var refreshToken = login.Headers.GetValues("Set-Cookie").Single().Split(';')[0]["hos_refresh=".Length..];
        var organisationToken = (await login.Content.ReadFromJsonAsync<JsonElement>(cancellationToken)).GetProperty("accessToken").GetString()!;

        using var select = new HttpRequestMessage(HttpMethod.Post, "/api/sessions/current/select-property")
        {
            Content = JsonContent.Create(new { tenantId = seed.A.TenantId.Value, propertyId = seed.A.PropertyId.Value }),
        };
        select.Headers.Authorization = new AuthenticationHeaderValue("Bearer", organisationToken);
        using var selected = await client.SendAsync(select, cancellationToken);
        selected.EnsureSuccessStatusCode();
        var propertyToken = (await selected.Content.ReadFromJsonAsync<JsonElement>(cancellationToken)).GetProperty("accessToken").GetString()!;

        return (propertyToken, refreshToken);
    }
}
