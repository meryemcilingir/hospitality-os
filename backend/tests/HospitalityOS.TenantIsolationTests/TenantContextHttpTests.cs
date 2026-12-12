using System.Net;
using System.Net.Http.Json;
using HospitalityOS.IntegrationTests;
using HospitalityOS.TenantIsolationTests.Probes;

namespace HospitalityOS.TenantIsolationTests;

/// <summary>
/// Claims → tenant context → unit of work → RLS, through HTTP and the full middleware pipeline. The fake authentication
/// handler stands in for JWT until task 0.7.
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
    public async Task T1_anonymous_request_fails_closed()
    {
        using var client = probe.Api.CreateClient();

        await AssertFailsClosedAsync(client);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("not-a-uuid", null)]
    [InlineData("00000000-0000-0000-0000-000000000000", null)]
    [InlineData("valid", "not-a-uuid")]
    [InlineData("valid,valid", null)]
    public async Task T1_authenticated_request_without_a_valid_tenant_claim_fails_closed(string? tenantClaim, string? propertyClaim)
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

        await AssertFailsClosedAsync(client);
    }

    [Fact]
    public async Task Tenant_ids_in_the_url_are_not_used_for_the_tenant_context()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = probe.Api.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "test-user");

        using var response = await client.GetAsync($"{ProbeApi.SessionRoute}?tid={tenant.TenantId}&tenantId={tenant.TenantId}", Token);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    private static async Task AssertFailsClosedAsync(HttpClient client)
    {
        using var response = await client.GetAsync(ProbeApi.SessionRoute, Token);
        var body = await response.Content.ReadAsStringAsync(Token);

        // No data, no tenant: the unit of work refused to open (MissingTenantContextException → 500 ProblemDetails).
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("server.unexpected_error", body, StringComparison.Ordinal);
        Assert.DoesNotContain("visiblePropertyIds", body, StringComparison.Ordinal);
    }
}
