using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.Identity.Tests;

/// <summary><c>GET /api/me/permissions</c>: the permission set the UI uses to hide what the user cannot do.</summary>
public sealed class MyPermissionsTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Returns_the_role_permissions_of_the_selected_property()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var user = await database.CreateStaffAsync(tenant, "HK", Token);
        using var client = SessionApi.Client(database.Api);
        var login = await SessionApi.LoginAsync(client, user, Token);

        var (status, body) = await GetAsync(client, login.AccessToken);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(tenant.TenantId.Value, body.GetProperty("tenantId").GetGuid());
        Assert.Equal(tenant.PropertyId.Value, body.GetProperty("propertyId").GetGuid());
        var permissions = body.GetProperty("permissions").EnumerateArray().Select(value => value.GetString()!).ToList();
        Assert.Contains(Permissions.Housekeeping.BoardView, permissions);
        Assert.DoesNotContain(Permissions.Platform.OutboxManage, permissions);
        Assert.Equal(permissions.Order(StringComparer.Ordinal), permissions);
    }

    [Fact]
    public async Task Without_a_selected_tenant_the_set_is_empty()
    {
        var tenantA = await database.CreateTenantAsync(Token);
        var tenantB = await database.CreateTenantAsync(Token);
        var user = await database.CreateStaffAsync(tenantA, "GM", Token);
        await database.AddMembershipAsync(user, tenantB.TenantId, Token);
        using var client = SessionApi.Client(database.Api);
        var login = await SessionApi.LoginAsync(client, user, Token);

        var (status, body) = await GetAsync(client, login.AccessToken);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("tenantId").ValueKind);
        Assert.Empty(body.GetProperty("permissions").EnumerateArray());
    }

    [Fact]
    public async Task Anonymous_caller_is_refused()
    {
        using var client = SessionApi.Client(database.Api);

        var (status, _) = await GetAsync(client, accessToken: null);

        Assert.Equal(HttpStatusCode.Unauthorized, status);
    }

    private static async Task<(HttpStatusCode Status, JsonElement Body)> GetAsync(HttpClient client, string? accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/me/permissions");
        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        using var response = await client.SendAsync(request, Token);
        var content = await response.Content.ReadAsStringAsync(Token);
        return (response.StatusCode, content.Length == 0 ? default : JsonDocument.Parse(content).RootElement.Clone());
    }
}
