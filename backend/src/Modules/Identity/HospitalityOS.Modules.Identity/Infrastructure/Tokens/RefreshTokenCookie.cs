using Microsoft.AspNetCore.Http;

namespace HospitalityOS.Modules.Identity.Infrastructure.Tokens;

/// <summary>
/// The refresh token travels only in an httpOnly, Secure, SameSite=Strict cookie scoped to the session endpoints
/// (security-and-authorization.md §1), so page scripts can never read it and other sites can never send it.
/// </summary>
internal static class RefreshTokenCookie
{
    public const string Name = "hos_refresh";

    /// <summary>Sent only to <c>/api/sessions/current</c> (refresh, logout, property selection).</summary>
    public const string Path = "/api/sessions/current";

    public static void Append(HttpResponse response, string value, DateTimeOffset expiresAt)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Append(Name, value, Options(expiresAt));
    }

    public static void Delete(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Delete(Name, Options(null));
    }

    public static string? Read(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Cookies.TryGetValue(Name, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
    }

    private static CookieOptions Options(DateTimeOffset? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expiresAt,
        IsEssential = true,
    };
}
