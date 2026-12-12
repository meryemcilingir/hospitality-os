using System.Net;
using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Modules.Identity.Tests;

/// <summary>Identity's default lockout: 5 wrong passwords lock the account for 5 minutes (security-and-authorization.md §6).</summary>
public sealed class LockoutTests(PostgresFixture database, ClockedApi clocked) : IClassFixture<ClockedApi>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_for_five_minutes()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var user = await database.CreateStaffAsync(tenant, "REC", Token);
        using var client = SessionApi.Client(clocked.Api);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await SessionApi.LoginAsync(client, user.Email, "wrong-password", Token)).Status);
        }

        var whileLocked = await SessionApi.LoginAsync(client, user, Token);
        clocked.Clock.Advance(TimeSpan.FromMinutes(5).Add(TimeSpan.FromSeconds(1)));
        var afterLockout = await SessionApi.LoginAsync(client, user, Token);

        // Locked: even the right password gets the same generic answer.
        Assert.Equal(HttpStatusCode.Unauthorized, whileLocked.Status);
        Assert.Equal("auth.invalid_credentials", whileLocked.Code);
        Assert.Equal(HttpStatusCode.OK, afterLockout.Status);
    }

    [Fact]
    public async Task Successful_login_resets_the_failure_count()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var user = await database.CreateStaffAsync(tenant, "REC", Token);
        using var client = SessionApi.Client(clocked.Api);

        for (var attempt = 0; attempt < 4; attempt++)
        {
            await SessionApi.LoginAsync(client, user.Email, "wrong-password", Token);
        }

        Assert.Equal(HttpStatusCode.OK, (await SessionApi.LoginAsync(client, user, Token)).Status);
        await SessionApi.LoginAsync(client, user.Email, "wrong-password", Token);
        Assert.Equal(HttpStatusCode.OK, (await SessionApi.LoginAsync(client, user, Token)).Status);
    }
}
