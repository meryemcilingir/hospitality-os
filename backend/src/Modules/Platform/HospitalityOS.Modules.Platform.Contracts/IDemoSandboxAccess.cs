using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.Platform.Contracts;

/// <summary>
/// The visitor's access to a demo sandbox (ADR-0007, rule T6): the sandbox id and the demo token answered when it was
/// created. Used by the demo role switch to learn which demo tenants the token opens.
/// </summary>
public interface IDemoSandboxAccess
{
    /// <summary>Demo mode (<c>Demo:Enabled</c>): without it, no demo endpoint is mapped.</summary>
    bool Enabled { get; }

    /// <summary>
    /// The sandbox's tenants when <paramref name="token"/> belongs to the sandbox, it has not expired and both tenants
    /// are demo tenants; otherwise <see langword="null"/> (the caller answers 404 and reveals nothing).
    /// </summary>
    Task<DemoSandboxGrant?> VerifyAsync(Guid sandboxId, string? token, CancellationToken cancellationToken);
}

/// <summary>An open sandbox: the template hotel's tenant, its sibling (Harbor City Hotel) and the expiry.</summary>
public sealed record DemoSandboxGrant(Guid SandboxId, TenantId Hotel, TenantId Sibling, DateTimeOffset ExpiresAt);
