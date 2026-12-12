namespace HospitalityOS.Modules.Identity.Domain.Users;

/// <summary>ASP.NET Core Identity's default lockout (security-and-authorization.md §6): 5 failed attempts → 5 minutes.</summary>
internal static class LockoutPolicy
{
    public const int MaxFailedAttempts = 5;

    public static readonly TimeSpan Duration = TimeSpan.FromMinutes(5);
}
