using System.Net;
using HospitalityOS.BuildingBlocks.Infrastructure.Security;
using HospitalityOS.BuildingBlocks.Infrastructure.Tenancy;
using HospitalityOS.IntegrationTests;
using Npgsql;

namespace HospitalityOS.Modules.Identity.Tests;

/// <summary>Refresh-token rotation with reuse detection (security-and-authorization.md §1, task 0.7).</summary>
public sealed class RefreshTests(PostgresFixture database, ClockedApi clocked) : IClassFixture<ClockedApi>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Refresh_rotates_the_token_and_keeps_session_and_context()
    {
        var (_, user) = await StaffAsync();
        using var client = SessionApi.Client(database.Api);
        var login = await SessionApi.LoginAsync(client, user, Token);

        var refreshed = await SessionApi.RefreshAsync(client, login.RefreshToken, Token);

        Assert.Equal(HttpStatusCode.OK, refreshed.Status);
        Assert.NotNull(refreshed.RefreshToken);
        Assert.NotEqual(login.RefreshToken, refreshed.RefreshToken);
        Assert.Equal(login.Claim(AuthClaimTypes.Session), refreshed.Claim(AuthClaimTypes.Session));
        Assert.Equal(login.Claim(TenantClaimTypes.TenantId), refreshed.Claim(TenantClaimTypes.TenantId));
        Assert.Equal(login.Claim(TenantClaimTypes.PropertyId), refreshed.Claim(TenantClaimTypes.PropertyId));
        Assert.True(refreshed.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Reusing_a_consumed_refresh_token_revokes_the_whole_session()
    {
        var (_, user) = await StaffAsync();
        using var client = SessionApi.Client(database.Api);
        var login = await SessionApi.LoginAsync(client, user, Token);
        var rotated = await SessionApi.RefreshAsync(client, login.RefreshToken, Token);

        var replay = await SessionApi.RefreshAsync(client, login.RefreshToken, Token);
        var legitimateAfterReplay = await SessionApi.RefreshAsync(client, rotated.RefreshToken, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, replay.Status);
        Assert.Equal("auth.refresh_token_reused", replay.Code);
        Assert.Contains("hos_refresh=;", replay.SetCookie, StringComparison.Ordinal);
        // The thief and the owner now share one fate: the newest token died with the session.
        Assert.Equal(HttpStatusCode.Unauthorized, legitimateAfterReplay.Status);
        Assert.Equal("auth.invalid_refresh_token", legitimateAfterReplay.Code);
        Assert.Equal("refresh_token_reused", await RevocationReasonAsync(login.Claim(AuthClaimTypes.Session)!));
    }

    [Fact]
    public async Task Parallel_refreshes_with_the_same_token_let_exactly_one_succeed()
    {
        var (_, user) = await StaffAsync();
        using var client = SessionApi.Client(database.Api);
        var login = await SessionApi.LoginAsync(client, user, Token);

        var calls = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SessionApi.RefreshAsync(client, login.RefreshToken, Token)));

        Assert.Single(calls, call => call.Status == HttpStatusCode.OK);
        Assert.All(calls.Where(call => call.Status != HttpStatusCode.OK), call => Assert.Equal(HttpStatusCode.Unauthorized, call.Status));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-token")]
    public async Task Missing_or_unknown_refresh_token_is_rejected(string? refreshToken)
    {
        using var client = SessionApi.Client(database.Api);

        var refreshed = await SessionApi.RefreshAsync(client, refreshToken, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, refreshed.Status);
        Assert.Equal("auth.invalid_refresh_token", refreshed.Code);
    }

    [Fact]
    public async Task Expired_refresh_token_is_rejected()
    {
        var (_, user) = await StaffAsync();
        using var client = SessionApi.Client(clocked.Api);
        var login = await SessionApi.LoginAsync(client, user, Token);

        clocked.Clock.Advance(TimeSpan.FromDays(7).Add(TimeSpan.FromMinutes(1)));
        var refreshed = await SessionApi.RefreshAsync(client, login.RefreshToken, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, refreshed.Status);
        Assert.Equal("auth.invalid_refresh_token", refreshed.Code);
    }

    [Fact]
    public async Task Refresh_drops_a_tenant_whose_membership_was_suspended()
    {
        var (tenant, user) = await StaffAsync();
        using var client = SessionApi.Client(database.Api);
        var login = await SessionApi.LoginAsync(client, user, Token);
        await SuspendMembershipAsync(tenant, user);

        var refreshed = await SessionApi.RefreshAsync(client, login.RefreshToken, Token);

        Assert.Equal(HttpStatusCode.OK, refreshed.Status);
        Assert.Null(refreshed.Claim(TenantClaimTypes.TenantId));
        Assert.Null(refreshed.Claim(TenantClaimTypes.PropertyId));
    }

    private async Task<(SeededTenant Tenant, SeededUser User)> StaffAsync()
    {
        var tenant = await database.CreateTenantAsync(Token);
        return (tenant, await database.CreateStaffAsync(tenant, "REC", Token));
    }

    private Task<string> RevocationReasonAsync(string sessionId) =>
        SqlHelpers.ScalarAsync<string>(
            database.AppConnectionString,
            "SELECT revocation_reason FROM identity.sessions WHERE id = @id",
            Token,
            ("id", Guid.Parse(sessionId)));

    private async Task SuspendMembershipAsync(SeededTenant tenant, SeededUser user)
    {
        await using var connection = new NpgsqlConnection(database.AppConnectionString);
        await connection.OpenAsync(Token);
        await using var transaction = await connection.BeginTransactionAsync(Token);
        await connection.ExecuteAsync($"SELECT set_config('app.tenant_id', '{tenant.TenantId}', true)", transaction, Token);
        await connection.ExecuteAsync($"UPDATE identity.memberships SET status = 'Suspended' WHERE user_id = '{user.UserId}'", transaction, Token);
        await transaction.CommitAsync(Token);
    }
}
