using System.Net;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.PropertySetup.Tests;

/// <summary><c>/api/property-settings</c>: configuration, currency lock (B4), validation and the settings event.</summary>
public sealed class PropertySettingsTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Settings_are_not_configured_until_the_first_put()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = await database.SignInAsync(tenant, "GM", Token);

        var before = await client.GetJsonAsync("/api/property-settings", Token);
        var put = await client.PutJsonAsync("/api/property-settings", SetupApi.Settings(), Token);
        var after = await client.GetJsonAsync("/api/property-settings", Token);

        Assert.Equal(HttpStatusCode.NotFound, before.Status);
        Assert.Equal("property.settings_not_configured", before.Code);
        Assert.Equal(HttpStatusCode.OK, put.Status);
        Assert.Equal(HttpStatusCode.OK, after.Status);
        Assert.Equal("Europe/Istanbul", after.Body.GetProperty("timeZoneId").GetString());
        Assert.Equal("EUR", after.Body.GetProperty("currency").GetString());
        Assert.Equal("14:00:00", after.Body.GetProperty("checkInTime").GetString());
        Assert.Equal(["en", "tr", "de"], after.Body.GetProperty("languages").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal("250.0000", after.Body.GetProperty("reversalLimit").GetProperty("amount").GetString());
        Assert.Equal("EUR", after.Body.GetProperty("reversalLimit").GetProperty("currency").GetString());
    }

    [Fact]
    public async Task B4_currency_cannot_change_once_configured()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = await database.SignInAsync(tenant, "GM", Token);
        await client.PutJsonAsync("/api/property-settings", SetupApi.Settings("EUR"), Token);

        var change = await client.PutJsonAsync("/api/property-settings", SetupApi.Settings("TRY"), Token);
        var current = await client.GetJsonAsync("/api/property-settings", Token);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, change.Status);
        Assert.Equal("property.currency_locked", change.Code);
        Assert.Equal("EUR", current.Body.GetProperty("currency").GetString());
    }

    [Fact]
    public async Task Settings_changes_publish_only_the_changed_keys()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = await database.SignInAsync(tenant, "GM", Token);
        await client.PutJsonAsync("/api/property-settings", SetupApi.Settings(), Token);
        await client.PutJsonAsync("/api/property-settings", SetupApi.Settings(reversalLimit: "300"), Token);
        await client.PutJsonAsync("/api/property-settings", SetupApi.Settings(reversalLimit: "300"), Token);

        var events = await database.EventsAsync("property", "property.settings-changed", tenant.TenantId, Token);

        Assert.Equal(2, events.Count);
        Assert.Contains("currency", events[0].GetProperty("changedKeys").EnumerateArray().Select(key => key.GetString()));
        Assert.Equal(["reversalLimit"], events[1].GetProperty("changedKeys").EnumerateArray().Select(key => key.GetString()));
    }

    [Theory]
    [InlineData("Mars/Olympus", "EUR", "1.00", "timeZoneId")]
    [InlineData("Europe/Istanbul", "EURO", "1.00", "currency")]
    [InlineData("Europe/Istanbul", "EUR", "-1", "reversalLimit")]
    [InlineData("Europe/Istanbul", "EUR", "1.00001", "reversalLimit")]
    public async Task Invalid_settings_are_rejected_per_field(string timeZoneId, string currency, string reversalLimit, string field)
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = await database.SignInAsync(tenant, "GM", Token);

        var response = await client.PutJsonAsync("/api/property-settings", SetupApi.Settings(currency, reversalLimit, timeZoneId), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.True(response.Body.GetProperty("errors").TryGetProperty(field, out _), response.ToString());
    }

    [Fact]
    public async Task Receptionist_may_not_change_settings()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = await database.SignInAsync(tenant, "REC", Token);

        var response = await client.PutJsonAsync("/api/property-settings", SetupApi.Settings(), Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.Status);
        Assert.Equal("auth.permission_denied", response.Code);
    }

    [Fact]
    public async Task Owner_at_organisation_level_must_select_a_property_first()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = await database.SignInAsync(tenant, "OW", Token, propertyScoped: false, selectProperty: false);

        var response = await client.GetJsonAsync("/api/room-types", Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.Status);
        Assert.Equal("tenant.property_context_missing", response.Code);
    }
}
