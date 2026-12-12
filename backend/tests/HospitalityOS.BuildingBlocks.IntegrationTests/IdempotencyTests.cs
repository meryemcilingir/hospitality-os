using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HospitalityOS.BuildingBlocks.IntegrationTests.Probes;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.BuildingBlocks.IntegrationTests;

/// <summary>Rule E5 through the real pipeline: header → idempotency behaviour inside the unit of work → PostgreSQL.</summary>
[Collection(Messaging.MessagingTestGroup.Name)]
public sealed class IdempotencyTests(PostgresFixture database, ProbeHost host) : IClassFixture<ProbeHost>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task E5_same_key_and_payload_executes_once_and_replays_the_stored_result()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = host.Api.CreateClientAsTenant(tenant.TenantId, tenant.PropertyId);
        var reference = Guid.CreateVersion7();
        var key = NewKey();
        var before = host.Gate.Executions;

        var first = await PostAsync(client, "/_test/charges", new { reference, amount = 120.5m }, key);
        var second = await PostAsync(client, "/_test/charges", new { reference, amount = 120.5m }, key);

        Assert.Equal(HttpStatusCode.OK, first.Status);
        Assert.Equal(HttpStatusCode.OK, second.Status);
        Assert.Equal(first.Body.GetProperty("chargeId").GetGuid(), second.Body.GetProperty("chargeId").GetGuid());
        Assert.False(first.Replayed);
        Assert.True(second.Replayed);
        Assert.Equal(before + 1, host.Gate.Executions);
        Assert.Equal(1L, await ChargesAsync(tenant, reference));
    }

    [Fact]
    public async Task E5_same_key_with_a_different_payload_returns_422()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = host.Api.CreateClientAsTenant(tenant.TenantId, tenant.PropertyId);
        var reference = Guid.CreateVersion7();
        var key = NewKey();

        await PostAsync(client, "/_test/charges", new { reference, amount = 10m }, key);
        var otherAmount = await PostAsync(client, "/_test/charges", new { reference, amount = 99m }, key);
        var otherCommand = await PostAsync(client, "/_test/charges/failing", new { reference, amount = 10m }, key);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, otherAmount.Status);
        Assert.Equal("idempotency.key_reused", otherAmount.Code);
        Assert.Equal("idempotency.key_reused", otherCommand.Code);
        Assert.Equal(1L, await ChargesAsync(tenant, reference));
    }

    [Fact]
    public async Task E5_concurrent_duplicate_returns_409_and_later_replays()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = host.Api.CreateClientAsTenant(tenant.TenantId, tenant.PropertyId);
        var reference = Guid.CreateVersion7();
        var key = NewKey();
        host.Gate.Reset();

        var running = PostAsync(client, "/_test/charges/slow", new { reference, amount = 5m }, key);
        await host.Gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30), Token);
        var duplicate = await PostAsync(client, "/_test/charges/slow", new { reference, amount = 5m }, key);
        host.Gate.Release.TrySetResult();
        var original = await running;
        var afterwards = await PostAsync(client, "/_test/charges/slow", new { reference, amount = 5m }, key);

        Assert.Equal(HttpStatusCode.Conflict, duplicate.Status);
        Assert.Equal("idempotency.request_in_progress", duplicate.Code);
        Assert.Equal(HttpStatusCode.OK, original.Status);
        Assert.True(afterwards.Replayed);
        Assert.Equal(original.Body.GetProperty("chargeId").GetGuid(), afterwards.Body.GetProperty("chargeId").GetGuid());
        Assert.Equal(1L, await ChargesAsync(tenant, reference));
    }

    [Fact]
    public async Task E5_failed_command_stores_nothing_so_the_key_can_be_retried()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = host.Api.CreateClientAsTenant(tenant.TenantId, tenant.PropertyId);
        var reference = Guid.CreateVersion7();
        var key = NewKey();
        var before = host.Gate.Executions;

        var first = await PostAsync(client, "/_test/charges/failing", new { reference, amount = 1m }, key);
        var second = await PostAsync(client, "/_test/charges/failing", new { reference, amount = 1m }, key);

        Assert.Equal("testing.charge_rejected", first.Code);
        Assert.Equal("testing.charge_rejected", second.Code);
        Assert.Equal(before + 2, host.Gate.Executions);
        Assert.Equal(0L, await ChargesAsync(tenant, reference));
        Assert.Equal(0L, await RecordsAsync(tenant, key));
    }

    [Fact]
    public async Task E5_records_expire_after_24_hours()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = host.Api.CreateClientAsTenant(tenant.TenantId, tenant.PropertyId);
        var reference = Guid.CreateVersion7();
        var key = NewKey();

        var first = await PostAsync(client, "/_test/charges", new { reference, amount = 7m }, key);
        host.Clock.Advance(TimeSpan.FromHours(23));
        var withinRetention = await PostAsync(client, "/_test/charges", new { reference, amount = 7m }, key);
        host.Clock.Advance(TimeSpan.FromHours(1).Add(TimeSpan.FromSeconds(1)));
        var afterRetention = await PostAsync(client, "/_test/charges", new { reference, amount = 7m }, key);

        Assert.True(withinRetention.Replayed);
        Assert.False(afterRetention.Replayed);
        Assert.NotEqual(first.Body.GetProperty("chargeId").GetGuid(), afterRetention.Body.GetProperty("chargeId").GetGuid());
        Assert.Equal(2L, await ChargesAsync(tenant, reference));
    }

    [Fact]
    public async Task E5_keys_are_scoped_per_tenant()
    {
        var tenantA = await database.CreateTenantAsync(Token);
        var tenantB = await database.CreateTenantAsync(Token);
        using var clientA = host.Api.CreateClientAsTenant(tenantA.TenantId, tenantA.PropertyId);
        using var clientB = host.Api.CreateClientAsTenant(tenantB.TenantId, tenantB.PropertyId);
        var reference = Guid.CreateVersion7();
        var key = NewKey();

        var inA = await PostAsync(clientA, "/_test/charges", new { reference, amount = 3m }, key);
        var inB = await PostAsync(clientB, "/_test/charges", new { reference, amount = 3m }, key);

        // B neither sees A's record nor gets A's result: its own command runs.
        Assert.False(inB.Replayed);
        Assert.NotEqual(inA.Body.GetProperty("chargeId").GetGuid(), inB.Body.GetProperty("chargeId").GetGuid());
        Assert.Equal(1L, await RecordsAsync(tenantA, key));
        Assert.Equal(1L, await RecordsAsync(tenantB, key));
    }

    [Fact]
    public async Task E5_idempotent_command_without_a_key_is_rejected()
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = host.Api.CreateClientAsTenant(tenant.TenantId, tenant.PropertyId);
        var before = host.Gate.Executions;

        var call = await PostAsync(client, "/_test/charges", new { reference = Guid.CreateVersion7(), amount = 1m }, key: null);

        Assert.Equal(HttpStatusCode.BadRequest, call.Status);
        Assert.Equal("idempotency.key_required", call.Code);
        Assert.Equal(before, host.Gate.Executions);
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("ünïcode")]
    public async Task Malformed_key_is_rejected_before_the_endpoint(string key)
    {
        var tenant = await database.CreateTenantAsync(Token);
        using var client = host.Api.CreateClientAsTenant(tenant.TenantId, tenant.PropertyId);

        var call = await PostAsync(client, "/_test/charges", new { reference = Guid.CreateVersion7(), amount = 1m }, key);
        var tooLong = await PostAsync(client, "/_test/charges", new { reference = Guid.CreateVersion7(), amount = 1m }, new string('k', 129));

        Assert.Equal("idempotency.key_invalid", call.Code);
        Assert.Equal("idempotency.key_invalid", tooLong.Code);
    }

    private static string NewKey() => Guid.NewGuid().ToString();

    private Task<long> ChargesAsync(SeededTenant tenant, Guid reference) =>
        TenantSql.ScalarAsync<long>(database, tenant.TenantId, "SELECT count(*) FROM audit_probe.charges WHERE reference = @reference", Token, ("reference", reference));

    private Task<long> RecordsAsync(SeededTenant tenant, string key) =>
        TenantSql.ScalarAsync<long>(database, tenant.TenantId, "SELECT count(*) FROM idempotency.idempotency_records WHERE key = @key", Token, ("key", key));

    private static async Task<(HttpStatusCode Status, JsonElement Body, string? Code, bool Replayed)> PostAsync(
        HttpClient client,
        string route,
        object body,
        string? key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, route) { Content = JsonContent.Create(body) };
        if (key is not null)
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        }

        using var response = await client.SendAsync(request, Token);
        var content = await response.Content.ReadAsStringAsync(Token);
        var json = content.Length == 0 ? default : JsonDocument.Parse(content).RootElement.Clone();
        var code = json.ValueKind == JsonValueKind.Object && json.TryGetProperty("code", out var value) ? value.GetString() : null;
        var replayed = response.Headers.TryGetValues("Idempotent-Replayed", out var values) && values.Single() == "true";
        return (response.StatusCode, json, code, replayed);
    }
}
