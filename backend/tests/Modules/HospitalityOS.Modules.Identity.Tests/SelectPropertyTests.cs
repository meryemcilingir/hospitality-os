using System.Net;
using HospitalityOS.BuildingBlocks.Infrastructure.Security;
using HospitalityOS.BuildingBlocks.Infrastructure.Tenancy;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.Identity.Tests;

/// <summary><c>POST /api/sessions/current/select-property</c> (tenant-less, ADR-0013).</summary>
public sealed class SelectPropertyTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task User_switches_to_a_property_of_another_tenant_and_refresh_keeps_it()
    {
        var tenantA = await database.CreateTenantAsync(Token);
        var tenantB = await database.CreateTenantAsync(Token);
        var user = await database.CreateStaffAsync(tenantA, "REC", Token);
        await database.AddMembershipAsync(user, tenantB.TenantId, Token);
        await database.AssignRoleAsync(user, tenantB.TenantId, "FDM", tenantB.PropertyId, Token);
        using var client = SessionApi.Client(database.Api);
        var login = await SessionApi.LoginAsync(client, user, Token);

        var selected = await SessionApi.SelectPropertyAsync(client, login.AccessToken, tenantB.TenantId.Value, tenantB.PropertyId.Value, Token);
        var refreshed = await SessionApi.RefreshAsync(client, login.RefreshToken, Token);

        Assert.Equal(HttpStatusCode.OK, selected.Status);
        Assert.Equal(tenantB.TenantId.ToString(), selected.Claim(TenantClaimTypes.TenantId));
        Assert.Equal(tenantB.PropertyId.ToString(), selected.Claim(TenantClaimTypes.PropertyId));
        Assert.Equal(login.Claim(AuthClaimTypes.Session), selected.Claim(AuthClaimTypes.Session));
        Assert.Null(selected.RefreshToken);
        Assert.Equal(tenantB.PropertyId.ToString(), refreshed.Claim(TenantClaimTypes.PropertyId));
    }

    [Fact]
    public async Task Organisation_level_user_may_select_the_tenant_or_any_property()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var owner = await database.CreateStaffAsync(tenant, "OW", Token, propertyScoped: false);
        using var client = SessionApi.Client(database.Api);
        var login = await SessionApi.LoginAsync(client, owner, Token);

        var property = await SessionApi.SelectPropertyAsync(client, login.AccessToken, tenant.TenantId.Value, tenant.PropertyId.Value, Token);
        var organisation = await SessionApi.SelectPropertyAsync(client, login.AccessToken, tenant.TenantId.Value, null, Token);

        Assert.Equal(tenant.PropertyId.ToString(), property.Claim(TenantClaimTypes.PropertyId));
        Assert.Equal(HttpStatusCode.OK, organisation.Status);
        Assert.Null(organisation.Claim(TenantClaimTypes.PropertyId));
    }

    [Fact]
    public async Task Tenant_without_membership_is_refused()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var foreign = await database.CreateTenantAsync(Token);
        var user = await database.CreateStaffAsync(tenant, "GM", Token);
        using var client = SessionApi.Client(database.Api);
        var login = await SessionApi.LoginAsync(client, user, Token);

        var selected = await SessionApi.SelectPropertyAsync(client, login.AccessToken, foreign.TenantId.Value, foreign.PropertyId.Value, Token);

        Assert.Equal(HttpStatusCode.Forbidden, selected.Status);
        Assert.Equal("auth.not_a_member", selected.Code);
    }

    [Fact]
    public async Task Property_without_a_covering_role_is_refused()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var otherProperty = await database.CreatePropertyAsync(tenant.TenantId, Token);
        var user = await database.CreateStaffAsync(tenant, "REC", Token);
        using var client = SessionApi.Client(database.Api);
        var login = await SessionApi.LoginAsync(client, user, Token);

        var selected = await SessionApi.SelectPropertyAsync(client, login.AccessToken, tenant.TenantId.Value, otherProperty.Value, Token);

        Assert.Equal(HttpStatusCode.Forbidden, selected.Status);
        Assert.Equal("auth.property_not_assigned", selected.Code);
    }

    [Fact]
    public async Task Anonymous_caller_gets_401()
    {
        using var client = SessionApi.Client(database.Api);

        var selected = await SessionApi.SelectPropertyAsync(client, accessToken: null, Guid.CreateVersion7(), null, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, selected.Status);
        Assert.Equal("auth.unauthenticated", selected.Code);
    }

    [Fact]
    public async Task Token_without_a_live_session_is_refused()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var user = await database.CreateStaffAsync(tenant, "GM", Token);
        using var client = SessionApi.Client(database.Api);
        var login = await SessionApi.LoginAsync(client, user, Token);
        using (await SessionApi.LogoutAsync(client, login.RefreshToken, accessToken: null, Token))
        {
        }

        var afterLogout = await SessionApi.SelectPropertyAsync(client, login.AccessToken, tenant.TenantId.Value, null, Token);
        var withoutSession = await SessionApi.SelectPropertyAsync(
            client,
            TestTokens.Issue(database.Api, (AuthClaimTypes.Subject, user.UserId.ToString())),
            tenant.TenantId.Value,
            null,
            Token);

        Assert.Equal("auth.session_invalid", afterLogout.Code);
        Assert.Equal("auth.session_invalid", withoutSession.Code);
    }
}
