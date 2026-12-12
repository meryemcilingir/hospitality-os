using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Idempotency;

/// <summary>
/// The stored result of an idempotent command (messaging-and-consistency.md §6). Written in the command's own
/// transaction, so only completed commands are ever visible; a running one is detected through an advisory lock.
/// </summary>
internal sealed class IdempotencyRecord
{
    public const int RequestTypeMaxLength = 512;
    public const int RequestHashLength = 32;

    public Guid Id { get; set; }

    public TenantId TenantId { get; set; }

    public string Key { get; set; } = string.Empty;

    /// <summary>Full name of the command type: a key reused for another endpoint is a mismatch too.</summary>
    public string RequestType { get; set; } = string.Empty;

    /// <summary>SHA-256 of the command serialised as JSON.</summary>
    public byte[] RequestHash { get; set; } = [];

    /// <summary>The successful result value as JSON (<c>null</c> for commands without a value).</summary>
    public string Response { get; set; } = "null";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
}
