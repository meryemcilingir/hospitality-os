using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;

namespace HospitalityOS.Modules.Identity.Domain.Sessions;

/// <summary>
/// One sign-in: created by login, carried as <c>sid</c> in every access token, continued by refresh-token rotation,
/// ended by logout or by refresh-token reuse. Remembers the selected tenant and property so a refresh re-issues the
/// same context. User-level and tenant-less like <see cref="Users.User"/> (ADR-0013): the selection is not ownership,
/// which is why its columns are not called <c>tenant_id</c>.
/// </summary>
internal sealed class UserSession
{
    public const int RevocationReasonMaxLength = 32;

    private UserSession(Guid id, UserId userId, TenantId? selectedTenantId, PropertyId? selectedPropertyId, DateTimeOffset createdAt)
    {
        Id = id;
        UserId = userId;
        SelectedTenantId = selectedTenantId;
        SelectedPropertyId = selectedPropertyId;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public UserId UserId { get; private set; }

    public TenantId? SelectedTenantId { get; private set; }

    public PropertyId? SelectedPropertyId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? RevocationReason { get; private set; }

    public bool IsActive => RevokedAt is null;

    public static UserSession Start(UserId userId, TenantId? tenantId, PropertyId? propertyId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureConsistent(tenantId, propertyId);
        var now = clock.UtcNow;
        return new UserSession(Guid.CreateVersion7(now), userId, tenantId, propertyId, now);
    }

    public void Select(TenantId? tenantId, PropertyId? propertyId)
    {
        EnsureActive();
        EnsureConsistent(tenantId, propertyId);
        SelectedTenantId = tenantId;
        SelectedPropertyId = propertyId;
    }

    /// <summary>Ends the session; idempotent (the first reason wins).</summary>
    public void Revoke(string reason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (RevokedAt is not null)
        {
            return;
        }

        RevokedAt = now;
        RevocationReason = reason.Length <= RevocationReasonMaxLength ? reason : reason[..RevocationReasonMaxLength];
    }

    private void EnsureActive()
    {
        if (!IsActive)
        {
            throw new InvalidOperationException("The session is revoked.");
        }
    }

    private static void EnsureConsistent(TenantId? tenantId, PropertyId? propertyId)
    {
        if (propertyId is not null && tenantId is null)
        {
            throw new ArgumentException("A property can only be selected together with its tenant.", nameof(propertyId));
        }
    }
}

/// <summary>Why a session ended.</summary>
internal static class SessionRevocationReasons
{
    public const string Logout = "logout";
    public const string RefreshTokenReused = "refresh_token_reused";
    public const string UserDisabled = "user_disabled";
}
