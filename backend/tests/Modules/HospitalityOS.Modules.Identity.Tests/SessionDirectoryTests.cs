using System.Text.Json;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.Identity.Tests;

/// <summary>
/// The tenants and properties a session may select, with names, in every session response (property picker, ADR-0013 §9).
/// </summary>
public sealed class SessionDirectoryTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Property_level_user_sees_the_tenant_and_only_the_assigned_property()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var otherProperty = await database.CreatePropertyAsync(tenant.TenantId, Token);
        var user = await database.CreateStaffAsync(tenant, "REC", Token);
        using var client = SessionApi.Client(database.Api);

        var login = await SessionApi.LoginAsync(client, user, Token);

        var tenants = Tenants(login.Body);
        var entry = Assert.Single(tenants);
        Assert.Equal(tenant.TenantId.Value, entry.Id);
        Assert.Equal("Test tenant", entry.Name);
        var property = Assert.Single(entry.Properties);
        Assert.Equal((tenant.PropertyId.Value, "Test hotel"), property);
        Assert.DoesNotContain(entry.Properties, candidate => candidate.Id == otherProperty.Value);
    }

    [Fact]
    public async Task Organisation_level_user_sees_every_property_of_the_tenant()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var second = await database.CreatePropertyAsync(tenant.TenantId, Token);
        var owner = await database.CreateStaffAsync(tenant, "OW", Token, propertyScoped: false);
        using var client = SessionApi.Client(database.Api);

        var login = await SessionApi.LoginAsync(client, owner, Token);

        var entry = Assert.Single(Tenants(login.Body));
        Assert.Equal(
            [(second.Value, "Second hotel"), (tenant.PropertyId.Value, "Test hotel")],
            entry.Properties);
    }

    [Fact]
    public async Task Multi_tenant_user_sees_own_tenants_only_and_selection_keeps_the_list()
    {
        var tenantA = await database.CreateTenantAsync(Token);
        var tenantB = await database.CreateTenantAsync(Token);
        var foreign = await database.CreateTenantAsync(Token);
        var user = await database.CreateStaffAsync(tenantA, "REC", Token);
        await database.AddMembershipAsync(user, tenantB.TenantId, Token);
        await database.AssignRoleAsync(user, tenantB.TenantId, "FDM", tenantB.PropertyId, Token);
        using var client = SessionApi.Client(database.Api);

        var login = await SessionApi.LoginAsync(client, user, Token);
        var selected = await SessionApi.SelectPropertyAsync(client, login.AccessToken, tenantB.TenantId.Value, tenantB.PropertyId.Value, Token);
        var refreshed = await SessionApi.RefreshAsync(client, login.RefreshToken, Token);

        foreach (var call in new[] { login, selected, refreshed })
        {
            var ids = Tenants(call.Body).Select(entry => entry.Id).ToList();
            Assert.Equal(2, ids.Count);
            Assert.Contains(tenantA.TenantId.Value, ids);
            Assert.Contains(tenantB.TenantId.Value, ids);
            Assert.DoesNotContain(foreign.TenantId.Value, ids);
        }
    }

    private static List<(Guid Id, string Name, List<(Guid Id, string Name)> Properties)> Tenants(JsonElement body) =>
        [
            .. body.GetProperty("tenants").EnumerateArray().Select(tenant => (
                tenant.GetProperty("id").GetGuid(),
                tenant.GetProperty("name").GetString()!,
                tenant.GetProperty("properties").EnumerateArray()
                    .Select(property => (property.GetProperty("id").GetGuid(), property.GetProperty("name").GetString()!))
                    .ToList())),
        ];
}
