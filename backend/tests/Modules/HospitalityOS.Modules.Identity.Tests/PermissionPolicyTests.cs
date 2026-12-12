using System.Net;
using System.Text.Json;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Security;
using HospitalityOS.BuildingBlocks.Infrastructure.Tenancy;
using HospitalityOS.IntegrationTests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace HospitalityOS.Modules.Identity.Tests;

/// <summary>
/// The permission policy (task 0.7) end to end: real login → JWT → tenant context → permissions resolved from role
/// assignments and system role templates → <c>RequirePermission</c> on test endpoints.
/// </summary>
public sealed class PermissionPolicyTests(PostgresFixture database, PermissionPolicyTests.ProbeApi probe) : IClassFixture<PermissionPolicyTests.ProbeApi>
{
    private const string ReservationsRoute = "/_test/reservations";
    private const string RolesRoute = "/_test/roles";
    private const string OutboxRoute = "/_test/outbox";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Receptionist_has_reservation_view_but_not_role_management()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var receptionist = await database.CreateStaffAsync(tenant, "REC", Token);
        using var client = await SignedInClientAsync(receptionist);

        Assert.Equal(HttpStatusCode.OK, (await GetAsync(client, ReservationsRoute)).Status);
        var roles = await GetAsync(client, RolesRoute);
        Assert.Equal(HttpStatusCode.Forbidden, roles.Status);
        Assert.Equal("auth.permission_denied", roles.Code);
    }

    [Fact]
    public async Task Organisation_role_covers_the_tenant_and_every_property_of_it()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var secondProperty = await database.CreatePropertyAsync(tenant.TenantId, Token);
        var owner = await database.CreateStaffAsync(tenant, "OW", Token, propertyScoped: false);

        using var organisation = Client(owner, tenant.TenantId.ToString());
        using var inProperty = Client(owner, tenant.TenantId.ToString(), secondProperty.ToString());

        Assert.Equal(HttpStatusCode.OK, (await GetAsync(organisation, RolesRoute)).Status);
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(inProperty, RolesRoute)).Status);
    }

    [Fact]
    public async Task Property_role_does_not_cover_another_property_of_the_same_tenant()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var secondProperty = await database.CreatePropertyAsync(tenant.TenantId, Token);
        var receptionist = await database.CreateStaffAsync(tenant, "REC", Token);

        using var ownProperty = Client(receptionist, tenant.TenantId.ToString(), tenant.PropertyId.ToString());
        using var otherProperty = Client(receptionist, tenant.TenantId.ToString(), secondProperty.ToString());
        using var noProperty = Client(receptionist, tenant.TenantId.ToString());

        Assert.Equal(HttpStatusCode.OK, (await GetAsync(ownProperty, ReservationsRoute)).Status);
        Assert.Equal("auth.permission_denied", (await GetAsync(otherProperty, ReservationsRoute)).Code);
        Assert.Equal("auth.permission_denied", (await GetAsync(noProperty, ReservationsRoute)).Code);
    }

    [Fact]
    public async Task Property_of_another_tenant_grants_nothing_even_to_an_owner()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var foreign = await database.CreateTenantAsync(Token);
        var owner = await database.CreateStaffAsync(tenant, "OW", Token, propertyScoped: false);

        using var client = Client(owner, tenant.TenantId.ToString(), foreign.PropertyId.ToString());

        Assert.Equal("auth.permission_denied", (await GetAsync(client, RolesRoute)).Code);
    }

    [Fact]
    public async Task Tenant_claim_without_membership_grants_nothing()
    {
        // A valid user with a token for a tenant it does not belong to (e.g. membership removed after issuing).
        var tenant = await database.CreateTenantAsync(Token);
        var foreign = await database.CreateTenantAsync(Token);
        var manager = await database.CreateStaffAsync(tenant, "GM", Token);

        using var client = Client(manager, foreign.TenantId.ToString(), foreign.PropertyId.ToString());

        Assert.Equal("auth.permission_denied", (await GetAsync(client, ReservationsRoute)).Code);
    }

    [Fact]
    public async Task Missing_tenant_and_missing_credentials_are_answered_before_permissions()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var manager = await database.CreateStaffAsync(tenant, "GM", Token);
        using var withoutTenant = Client(manager);
        using var anonymous = probe.Api.CreateHttpsClient();

        var noTenant = await GetAsync(withoutTenant, ReservationsRoute);
        var noCredentials = await GetAsync(anonymous, ReservationsRoute);

        Assert.Equal(HttpStatusCode.Forbidden, noTenant.Status);
        Assert.Equal("tenant.context_missing", noTenant.Code);
        Assert.Equal(HttpStatusCode.Unauthorized, noCredentials.Status);
        Assert.Equal("auth.unauthenticated", noCredentials.Code);
    }

    [Fact]
    public async Task Platform_permission_needs_the_platform_claim_but_no_tenant()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var owner = await database.CreateStaffAsync(tenant, "OW", Token, propertyScoped: false);
        var admin = await database.CreateUserAsync(Token, isPlatformAdmin: true);
        using var sessions = SessionApi.Client(probe.Api);
        var adminLogin = await SessionApi.LoginAsync(sessions, admin, Token);
        using var adminClient = probe.Api.CreateHttpsClient().WithBearer(adminLogin.AccessToken);
        using var ownerClient = Client(owner, tenant.TenantId.ToString());

        Assert.Equal(HttpStatusCode.OK, (await GetAsync(adminClient, OutboxRoute)).Status);
        Assert.Equal("auth.permission_denied", (await GetAsync(ownerClient, OutboxRoute)).Code);
        Assert.Equal("tenant.context_missing", (await GetAsync(adminClient, ReservationsRoute)).Code);
    }

    private async Task<HttpClient> SignedInClientAsync(SeededUser user)
    {
        using var sessions = SessionApi.Client(probe.Api);
        var login = await SessionApi.LoginAsync(sessions, user, Token);
        Assert.Equal(HttpStatusCode.OK, login.Status);
        return probe.Api.CreateHttpsClient().WithBearer(login.AccessToken);
    }

    /// <summary>A token for a real user with chosen tenant/property claims (what a stale or hand-picked token would carry).</summary>
    private HttpClient Client(SeededUser user, string? tenantId = null, string? propertyId = null)
    {
        var claims = new List<(string, string)> { (AuthClaimTypes.Subject, user.UserId.ToString()) };
        if (tenantId is not null)
        {
            claims.Add((TenantClaimTypes.TenantId, tenantId));
        }

        if (propertyId is not null)
        {
            claims.Add((TenantClaimTypes.PropertyId, propertyId));
        }

        return probe.Api.CreateClientWithClaims([.. claims]);
    }

    private static async Task<(HttpStatusCode Status, string? Code)> GetAsync(HttpClient client, string route)
    {
        using var response = await client.GetAsync(route, Token);
        var content = await response.Content.ReadAsStringAsync(Token);
        var code = content.Length > 0 && JsonDocument.Parse(content).RootElement.TryGetProperty("code", out var value) ? value.GetString() : null;
        return (response.StatusCode, code);
    }

    /// <summary>The API with three test endpoints, each declaring one permission like a real feature endpoint.</summary>
    public sealed class ProbeApi(PostgresFixture database) : IAsyncLifetime
    {
        public ApiFactory Api { get; } = new(
            database,
            configureServices: services => TestEndpoints.Add(services, endpoints =>
            {
                endpoints.MapGet(ReservationsRoute, () => Results.Ok()).RequirePermission(Permissions.Reservations.View);
                endpoints.MapGet(RolesRoute, () => Results.Ok()).RequirePermission(Permissions.Roles.Manage);
                endpoints.MapGet(OutboxRoute, () => Results.Ok()).RequirePermission(Permissions.Platform.OutboxManage);
            }));

        public ValueTask InitializeAsync() => new(Api.StartAsync());

        public ValueTask DisposeAsync() => Api.DisposeAsync();
    }
}
