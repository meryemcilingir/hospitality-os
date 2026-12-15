using System.Net;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.Identity.Tests;

/// <summary>
/// Task 2.9: per-IP rate limits of login and refresh (security-and-authorization.md §6) and the security events of the
/// tenant-less sign-in flow — login succeeded or failed, refresh-token reuse — in <c>audit.security_events</c> (§7).
/// </summary>
public sealed class SignInProtectionTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_is_limited_per_client_ip_with_429_and_retry_after()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var user = await database.CreateStaffAsync(tenant, "REC", Token);
        await using var api = new ApiFactory(database, settings: new Dictionary<string, string> { ["RateLimiting:Enabled"] = "true", ["RateLimiting:SignInPerMinute"] = "3" });
        await api.StartAsync();
        using var client = SessionApi.Client(api);

        var statuses = new List<HttpStatusCode>();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            statuses.Add((await SessionApi.LoginAsync(client, user.Email, "wrong password", Token)).Status);
        }

        // The fourth attempt is refused before the password is checked, even with the right one.
        using var raw = api.CreateHttpsClient();
        using var limited = await raw.PostAsync(
            new Uri("/api/sessions", UriKind.Relative), System.Net.Http.Json.JsonContent.Create(new { email = user.Email, password = user.Password }), Token);

        Assert.All(statuses, status => Assert.Equal(HttpStatusCode.Unauthorized, status));
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.NotNull(limited.Headers.RetryAfter);
        Assert.Contains("rate_limit.exceeded", await limited.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refresh_is_limited_per_client_ip()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var user = await database.CreateStaffAsync(tenant, "REC", Token);
        await using var api = new ApiFactory(database, settings: new Dictionary<string, string> { ["RateLimiting:Enabled"] = "true", ["RateLimiting:RefreshPerMinute"] = "2" });
        await api.StartAsync();
        using var client = SessionApi.Client(api);
        var login = await SessionApi.LoginAsync(client, user, Token);

        var first = await SessionApi.RefreshAsync(client, login.RefreshToken, Token);
        var second = await SessionApi.RefreshAsync(client, first.RefreshToken, Token);
        var third = await SessionApi.RefreshAsync(client, second.RefreshToken, Token);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests), (first.Status, second.Status, third.Status));
    }

    [Fact]
    public async Task Logins_and_refresh_token_reuse_are_security_events_without_personal_data()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var user = await database.CreateStaffAsync(tenant, "REC", Token);
        using var client = SessionApi.Client(database.Api);
        var unknown = $"nobody-{Guid.NewGuid():N}@example.test";

        await SessionApi.LoginAsync(client, user.Email, "wrong password", Token);
        await SessionApi.LoginAsync(client, unknown, "whatever", Token);
        var login = await SessionApi.LoginAsync(client, user, Token);
        await SessionApi.RefreshAsync(client, login.RefreshToken, Token);
        await SessionApi.RefreshAsync(client, login.RefreshToken, Token);

        Assert.Equal("wrong_password", await EventAsync("login.failed", user.UserId));
        Assert.Equal(1L, await CountAsync("kind = 'login.succeeded' AND user_id = @u AND tenant_id = @t", user.UserId, tenant.TenantId.Value));
        Assert.Equal("session_revoked", await EventAsync("session.refresh_token_reused", user.UserId));
        // The unknown account left an event (with the client IP; the in-process test server has none), but no trace of
        // the e-mail address anywhere.
        Assert.True(await CountAsync("kind = 'login.failed' AND outcome = 'unknown_account' AND user_id IS NULL", Guid.Empty, Guid.Empty) > 0);
        Assert.Equal(0L, await SqlHelpers.ScalarAsync<long>(
            database.SuperuserConnectionString, "SELECT count(*) FROM audit.security_events e WHERE row_to_json(e)::text LIKE '%' || @mail || '%'", Token, ("mail", unknown)));
    }

    private Task<string?> EventAsync(string kind, Guid user) =>
        SqlHelpers.ScalarAsync<string?>(
            database.SuperuserConnectionString,
            "SELECT outcome FROM audit.security_events WHERE kind = @k AND user_id = @u ORDER BY occurred_at DESC LIMIT 1",
            Token,
            ("k", kind),
            ("u", user));

    private Task<long> CountAsync(string condition, Guid user, Guid tenant) =>
        SqlHelpers.ScalarAsync<long>(database.SuperuserConnectionString, $"SELECT count(*) FROM audit.security_events WHERE {condition}", Token, ("u", user), ("t", tenant));
}
