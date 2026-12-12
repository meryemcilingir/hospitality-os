using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HospitalityOS.IntegrationTests;
using HospitalityOS.TenantIsolationTests.Probes;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.TenantIsolationTests;

/// <summary>
/// Claims → tenant context → authorization → unit of work → RLS, through HTTP and the full middleware pipeline. A caller
/// without credentials gets 401, one without a valid tenant 403 <c>tenant.context_missing</c>; tenant-less database
/// access inside the code stays a 500 (it is a bug). The fake authentication handler stands in for JWT until task 0.7.
/// </summary>
public sealed class TenantContextHttpTests(PostgresFixture database, ProbeApiFixture probe) : IClassFixture<ProbeApiFixture>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Tenant_and_property_come_from_the_token_claims_and_scope_the_database_session()
    {
        var tenantA = await database.CreateTenantAsync(Token);
        var tenantB = await database.CreateTenantAsync(Token);
        using var client = probe.Api.CreateClient().AsTenant(tenantA.TenantId, tenantA.PropertyId);

        var snapshot = await client.GetFromJsonAsync<SessionSnapshot>(ProbeApi.SessionRoute, Token);

        Assert.NotNull(snapshot);
        Assert.Equal(DatabaseRoles.App, snapshot.CurrentUser);
        Assert.Equal(tenantA.TenantId.ToString(), snapshot.TenantSetting);
        Assert.Equal(tenantA.PropertyId.Value, snapshot.ContextPropertyId);
        Assert.Equal([tenantA.PropertyId.Value], snapshot.VisiblePropertyIds);
        Assert.DoesNotContain(tenantB.PropertyId.Value, snapshot.VisiblePropertyIds);
    }

    [Fact]
    public async Task Tenant_without_property_claim_is_an_organisation_level_caller()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = probe.Api.CreateClient().AsTenant(tenant.TenantId);

        var snapshot = await client.GetFromJsonAsync<SessionSnapshot>(ProbeApi.SessionRoute, Token);

        Assert.NotNull(snapshot);
        Assert.Equal(tenant.TenantId.ToString(), snapshot.TenantSetting);
        Assert.Null(snapshot.ContextPropertyId);
    }

    [Fact]
    public async Task T1_anonymous_request_is_rejected_with_401()
    {
        using var client = probe.Api.CreateClient();

        await AssertRejectedAsync(client, HttpStatusCode.Unauthorized, "auth.unauthenticated");
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("not-a-uuid", null)]
    [InlineData("00000000-0000-0000-0000-000000000000", null)]
    [InlineData("valid", "not-a-uuid")]
    [InlineData("valid,valid", null)]
    public async Task T1_authenticated_request_without_a_valid_tenant_claim_is_rejected_with_403(string? tenantClaim, string? propertyClaim)
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = probe.Api.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "test-user");
        foreach (var value in tenantClaim?.Split(',') ?? [])
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, value == "valid" ? tenant.TenantId.ToString() : value);
        }

        if (propertyClaim is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.PropertyHeader, propertyClaim);
        }

        await AssertRejectedAsync(client, HttpStatusCode.Forbidden, "tenant.context_missing");
    }

    [Fact]
    public async Task Tenant_ids_in_the_url_are_not_used_for_the_tenant_context()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = probe.Api.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "test-user");

        using var response = await client.GetAsync($"{ProbeApi.SessionRoute}?tid={tenant.TenantId}&tenantId={tenant.TenantId}", Token);
        var body = await response.Content.ReadAsStringAsync(Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("tenant.context_missing", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task T1_tenant_less_database_access_inside_the_code_stays_a_500()
    {
        // The caller is fine; the code is not: it dispatches in a scope without tenant. That is a bug, not a client error.
        var tenant = await database.CreateTenantAsync(Token);
        using var client = probe.Api.CreateClient().AsTenant(tenant.TenantId, tenant.PropertyId);

        using var response = await client.GetAsync(ProbeApi.TenantlessScopeRoute, Token);
        var body = await response.Content.ReadAsStringAsync(Token);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("server.unexpected_error", body, StringComparison.Ordinal);
        Assert.DoesNotContain("visiblePropertyIds", body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Infrastructure_probes_stay_anonymous(string route)
    {
        using var client = database.Api.CreateClient();

        using var response = await client.GetAsync(route, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task AssertRejectedAsync(HttpClient client, HttpStatusCode expectedStatus, string expectedCode)
    {
        var calls = probe.Api.Services.GetRequiredService<ProbeCalls>();
        var callsBefore = calls.Count;
        using var response = await client.GetAsync(ProbeApi.SessionRoute, Token);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Token);

        // Refused at the HTTP edge: ProblemDetails with a stable code, no data, and the handler never ran.
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(expectedCode, problem.GetProperty("code").GetString());
        Assert.True(problem.TryGetProperty("traceId", out _));
        Assert.False(problem.TryGetProperty("visiblePropertyIds", out _));
        Assert.Equal(callsBefore, calls.Count);
    }
}
