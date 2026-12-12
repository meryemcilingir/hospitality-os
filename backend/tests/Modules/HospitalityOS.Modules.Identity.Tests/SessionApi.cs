using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HospitalityOS.IntegrationTests;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.JsonWebTokens;

namespace HospitalityOS.Modules.Identity.Tests;

/// <summary>The answer of a session endpoint, with the refresh cookie it set (if any) and the access token's claims.</summary>
internal sealed record SessionCall(HttpStatusCode Status, JsonElement Body, string? SetCookie, CacheControlHeaderValue? CacheControl)
{
    public string AccessToken => Body.GetProperty("accessToken").GetString()!;

    public string Code => Body.GetProperty("code").GetString()!;

    /// <summary>The refresh token from <c>Set-Cookie</c>, or null when none (or a deletion) was sent.</summary>
    public string? RefreshToken
    {
        get
        {
            const string Prefix = "hos_refresh=";
            if (SetCookie is null || !SetCookie.StartsWith(Prefix, StringComparison.Ordinal))
            {
                return null;
            }

            var value = SetCookie[Prefix.Length..].Split(';')[0];
            return value.Length == 0 ? null : value;
        }
    }

    public string? Claim(string type) => Claims(type).SingleOrDefault();

    public IReadOnlyList<string> Claims(string type) =>
        [.. new JsonWebTokenHandler().ReadJsonWebToken(AccessToken).Claims.Where(claim => claim.Type == type).Select(claim => claim.Value)];
}

/// <summary>
/// Calls the session endpoints like a browser would, but with the refresh cookie handled by hand: tests can then
/// replay an old cookie or send the same one twice in parallel.
/// </summary>
internal static class SessionApi
{
    public const string CookieName = "hos_refresh";

    public static HttpClient Client(ApiFactory api) =>
        api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = TestTokens.BaseAddress, HandleCookies = false });

    public static async Task<SessionCall> LoginAsync(HttpClient client, string email, string password, CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync("/api/sessions", new { email, password }, cancellationToken);
        return await ReadAsync(response, cancellationToken);
    }

    public static Task<SessionCall> LoginAsync(HttpClient client, SeededUser user, CancellationToken cancellationToken) =>
        LoginAsync(client, user.Email, user.Password, cancellationToken);

    public static async Task<SessionCall> RefreshAsync(HttpClient client, string? refreshToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/sessions/current/refresh");
        AddCookie(request, refreshToken);
        using var response = await client.SendAsync(request, cancellationToken);
        return await ReadAsync(response, cancellationToken);
    }

    public static async Task<HttpResponseMessage> LogoutAsync(HttpClient client, string? refreshToken, string? accessToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, "/api/sessions/current");
        AddCookie(request, refreshToken);
        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return await client.SendAsync(request, cancellationToken);
    }

    public static async Task<SessionCall> SelectPropertyAsync(
        HttpClient client,
        string? accessToken,
        Guid tenantId,
        Guid? propertyId,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/sessions/current/select-property")
        {
            Content = JsonContent.Create(new { tenantId, propertyId }),
        };
        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        using var response = await client.SendAsync(request, cancellationToken);
        return await ReadAsync(response, cancellationToken);
    }

    private static void AddCookie(HttpRequestMessage request, string? refreshToken)
    {
        if (refreshToken is not null)
        {
            request.Headers.Add("Cookie", $"{CookieName}={refreshToken}");
        }
    }

    private static async Task<SessionCall> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        var body = content.Length == 0 ? default : JsonDocument.Parse(content).RootElement.Clone();
        var setCookie = response.Headers.TryGetValues("Set-Cookie", out var values) ? values.SingleOrDefault() : null;
        return new SessionCall(response.StatusCode, body, setCookie, response.Headers.CacheControl);
    }
}
