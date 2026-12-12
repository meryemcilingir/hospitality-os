using System.Net;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.Identity.Tests;

/// <summary><c>DELETE /api/sessions/current</c>: ends the session; idempotent.</summary>
public sealed class LogoutTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Logout_with_the_cookie_ends_the_session_and_clears_the_cookie()
    {
        var user = await StaffAsync();
        using var client = SessionApi.Client(database.Api);
        var login = await SessionApi.LoginAsync(client, user, Token);

        using var logout = await SessionApi.LogoutAsync(client, login.RefreshToken, accessToken: null, Token);
        var refresh = await SessionApi.RefreshAsync(client, login.RefreshToken, Token);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Contains(logout.Headers.GetValues("Set-Cookie"), cookie => cookie.StartsWith("hos_refresh=;", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.Status);
        Assert.Equal("auth.invalid_refresh_token", refresh.Code);
    }

    [Fact]
    public async Task Logout_with_only_the_access_token_ends_its_session()
    {
        var user = await StaffAsync();
        using var client = SessionApi.Client(database.Api);
        var login = await SessionApi.LoginAsync(client, user, Token);

        using var logout = await SessionApi.LogoutAsync(client, refreshToken: null, login.AccessToken, Token);
        var refresh = await SessionApi.RefreshAsync(client, login.RefreshToken, Token);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.Status);
    }

    [Fact]
    public async Task Logout_is_idempotent_and_needs_no_credentials()
    {
        using var client = SessionApi.Client(database.Api);

        using var anonymous = await SessionApi.LogoutAsync(client, refreshToken: null, accessToken: null, Token);
        using var unknown = await SessionApi.LogoutAsync(client, "unknown-token", accessToken: null, Token);

        Assert.Equal(HttpStatusCode.NoContent, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, unknown.StatusCode);
    }

    private async Task<SeededUser> StaffAsync()
    {
        var tenant = await database.CreateTenantAsync(Token);
        return await database.CreateStaffAsync(tenant, "REC", Token);
    }
}
