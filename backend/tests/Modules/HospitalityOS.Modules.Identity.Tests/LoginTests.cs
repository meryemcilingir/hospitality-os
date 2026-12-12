using System.Net;
using HospitalityOS.BuildingBlocks.Infrastructure.Security;
using HospitalityOS.BuildingBlocks.Infrastructure.Tenancy;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.Identity.Tests;

/// <summary><c>POST /api/sessions</c> with real users, memberships and role assignments (task 0.7, ADR-0013).</summary>
public sealed class LoginTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_with_one_tenant_and_one_property_starts_a_session_in_that_property()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var user = await database.CreateStaffAsync(tenant, "REC", Token);
        using var client = SessionApi.Client(database.Api);

        var login = await SessionApi.LoginAsync(client, user, Token);

        Assert.Equal(HttpStatusCode.OK, login.Status);
        Assert.Equal(user.UserId.ToString(), login.Claim(AuthClaimTypes.Subject));
        Assert.Equal(tenant.TenantId.ToString(), login.Claim(TenantClaimTypes.TenantId));
        Assert.Equal(tenant.PropertyId.ToString(), login.Claim(TenantClaimTypes.PropertyId));
        Assert.True(Guid.TryParse(login.Claim(AuthClaimTypes.Session), out _));
        Assert.Null(login.Claim(AuthClaimTypes.PlatformAdmin));
        Assert.Equal(tenant.TenantId.Value, login.Body.GetProperty("tenantId").GetGuid());
        Assert.Equal("REC", login.Body.GetProperty("roleAssignments")[0].GetProperty("roleCode").GetString());
        Assert.True(login.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Refresh_token_is_only_in_an_http_only_secure_strict_cookie_for_the_session_endpoints()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var user = await database.CreateStaffAsync(tenant, "REC", Token);
        using var client = SessionApi.Client(database.Api);

        var login = await SessionApi.LoginAsync(client, user, Token);

        Assert.NotNull(login.RefreshToken);
        var attributes = login.SetCookie!.ToLowerInvariant();
        Assert.Contains("httponly", attributes, StringComparison.Ordinal);
        Assert.Contains("secure", attributes, StringComparison.Ordinal);
        Assert.Contains("samesite=strict", attributes, StringComparison.Ordinal);
        Assert.Contains("path=/api/sessions/current", attributes, StringComparison.Ordinal);
        Assert.DoesNotContain(login.RefreshToken, login.Body.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Email_is_case_insensitive()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var user = await database.CreateStaffAsync(tenant, "GM", Token);
        using var client = SessionApi.Client(database.Api);

        var login = await SessionApi.LoginAsync(client, $"  {user.Email.ToUpperInvariant()} ", user.Password, Token);

        Assert.Equal(HttpStatusCode.OK, login.Status);
    }

    [Fact]
    public async Task Wrong_password_unknown_email_and_disabled_user_get_the_same_answer()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var user = await database.CreateStaffAsync(tenant, "REC", Token);
        var disabled = await database.CreateUserAsync(Token, active: false);
        using var client = SessionApi.Client(database.Api);

        var calls = new[]
        {
            await SessionApi.LoginAsync(client, user.Email, "wrong-password", Token),
            await SessionApi.LoginAsync(client, "nobody@example.test", user.Password, Token),
            await SessionApi.LoginAsync(client, disabled, Token),
        };

        Assert.All(calls, call =>
        {
            Assert.Equal(HttpStatusCode.Unauthorized, call.Status);
            Assert.Equal("auth.invalid_credentials", call.Code);
            Assert.Null(call.SetCookie);
        });
    }

    [Fact]
    public async Task User_without_an_active_membership_is_refused()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var noMembership = await database.CreateUserAsync(Token);
        var suspended = await database.CreateUserAsync(Token);
        await database.AddMembershipAsync(suspended, tenant.TenantId, Token, active: false);
        using var client = SessionApi.Client(database.Api);

        var withoutMembership = await SessionApi.LoginAsync(client, noMembership, Token);
        var withSuspendedMembership = await SessionApi.LoginAsync(client, suspended, Token);

        Assert.Equal(HttpStatusCode.Forbidden, withoutMembership.Status);
        Assert.Equal("auth.no_active_membership", withoutMembership.Code);
        Assert.Equal("auth.no_active_membership", withSuspendedMembership.Code);
    }

    [Fact]
    public async Task User_with_several_tenants_starts_without_a_tenant_and_sees_all_assignments()
    {
        var tenantA = await database.CreateTenantAsync(Token);
        var tenantB = await database.CreateTenantAsync(Token);
        var user = await database.CreateStaffAsync(tenantA, "REC", Token);
        await database.AddMembershipAsync(user, tenantB.TenantId, Token);
        await database.AssignRoleAsync(user, tenantB.TenantId, "GM", tenantB.PropertyId, Token);
        using var client = SessionApi.Client(database.Api);

        var login = await SessionApi.LoginAsync(client, user, Token);

        Assert.Equal(HttpStatusCode.OK, login.Status);
        Assert.Null(login.Claim(TenantClaimTypes.TenantId));
        Assert.Null(login.Claim(TenantClaimTypes.PropertyId));
        var tenants = login.Body.GetProperty("roleAssignments").EnumerateArray().Select(item => item.GetProperty("tenantId").GetGuid()).ToHashSet();
        Assert.Equal(new HashSet<Guid> { tenantA.TenantId.Value, tenantB.TenantId.Value }, tenants);
    }

    [Fact]
    public async Task Organisation_level_user_starts_in_the_tenant_without_a_property()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var owner = await database.CreateStaffAsync(tenant, "OW", Token, propertyScoped: false);
        using var client = SessionApi.Client(database.Api);

        var login = await SessionApi.LoginAsync(client, owner, Token);

        Assert.Equal(tenant.TenantId.ToString(), login.Claim(TenantClaimTypes.TenantId));
        Assert.Null(login.Claim(TenantClaimTypes.PropertyId));
    }

    [Fact]
    public async Task Platform_admin_without_membership_signs_in_with_the_platform_claim_and_no_tenant()
    {
        var admin = await database.CreateUserAsync(Token, isPlatformAdmin: true);
        using var client = SessionApi.Client(database.Api);

        var login = await SessionApi.LoginAsync(client, admin, Token);

        Assert.Equal(HttpStatusCode.OK, login.Status);
        Assert.Equal("true", login.Claim(AuthClaimTypes.PlatformAdmin));
        Assert.Null(login.Claim(TenantClaimTypes.TenantId));
    }

    [Fact]
    public async Task T7_login_only_reveals_the_users_own_assignments()
    {
        // ADR-0013 through HTTP: B is in the same tenant with another role; A's login lists only A's rows.
        var tenant = await database.CreateTenantAsync(Token);
        var userA = await database.CreateStaffAsync(tenant, "HK", Token);
        await database.CreateStaffAsync(tenant, "GM", Token);
        using var client = SessionApi.Client(database.Api);

        var login = await SessionApi.LoginAsync(client, userA, Token);

        var roles = login.Body.GetProperty("roleAssignments").EnumerateArray().Select(item => item.GetProperty("roleCode").GetString()).ToList();
        Assert.Equal(["HK"], roles);
    }

    [Theory]
    [InlineData("", "secret")]
    [InlineData("someone@example.test", "")]
    public async Task Missing_credentials_are_a_validation_error(string email, string password)
    {
        using var client = SessionApi.Client(database.Api);

        var login = await SessionApi.LoginAsync(client, email, password, Token);

        Assert.Equal(HttpStatusCode.BadRequest, login.Status);
        Assert.Equal("request.validation_failed", login.Code);
    }
}
