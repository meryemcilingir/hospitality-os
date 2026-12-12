using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using HospitalityOS.BuildingBlocks.Time;

namespace HospitalityOS.Modules.Identity.Domain.Sessions;

/// <summary>
/// One link of a session's refresh-token chain. Only the SHA-256 hash is stored; the token itself (256 random bits)
/// lives in the client's httpOnly cookie. Each token is usable once: refreshing marks it used and issues the next;
/// presenting a used token again is reuse, which revokes the whole session (security-and-authorization.md §1).
/// </summary>
internal sealed class RefreshToken
{
    public const int HashLength = 32;
    private const int TokenBytes = 32;

    private RefreshToken(Guid id, Guid sessionId, byte[] tokenHash, DateTimeOffset createdAt, DateTimeOffset expiresAt)
    {
        Id = id;
        SessionId = sessionId;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public Guid Id { get; private set; }

    public Guid SessionId { get; private set; }

    public byte[] TokenHash { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    /// <summary>A new token for <paramref name="session"/> and its plaintext value, which is never stored.</summary>
    public static (RefreshToken Token, string Value) Issue(UserSession session, TimeSpan lifetime, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(clock);
        if (lifetime <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(lifetime), lifetime, "The lifetime must be positive.");
        }

        var value = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));
        var now = clock.UtcNow;
        return (new RefreshToken(Guid.CreateVersion7(now), session.Id, Hash(value), now, now + lifetime), value);
    }

    /// <summary>The stored form of a token value (SHA-256 of its UTF-8 bytes).</summary>
    public static byte[] Hash(string value) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(value ?? throw new ArgumentNullException(nameof(value))));

    public bool IsExpired(DateTimeOffset now) => ExpiresAt <= now;
}
