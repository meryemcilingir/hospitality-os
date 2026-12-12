namespace HospitalityOS.BuildingBlocks.Idempotency;

/// <summary>
/// The idempotency key of the current scope: from the <c>Idempotency-Key</c> header for HTTP requests, or set by an
/// orchestrator for its steps (e.g. <c>automation:{executionId}:{actionIndex}</c>, messaging-and-consistency.md §6).
/// </summary>
public sealed class IdempotencyKey
{
    public const int MaxLength = 128;

    /// <summary>The key, or <see langword="null"/> when the caller sent none.</summary>
    public string? Value { get; private set; }

    /// <summary>The command was not executed again; its stored result was returned (set by the idempotency behaviour).</summary>
    public bool Replayed { get; private set; }

    /// <summary>A key is 1–<see cref="MaxLength"/> visible ASCII characters (no spaces).</summary>
    public static bool IsValid(string? value) =>
        value is { Length: > 0 and <= MaxLength } && value.All(character => character is > ' ' and <= '~');

    public void Set(string value)
    {
        if (!IsValid(value))
        {
            throw new ArgumentException($"An idempotency key is 1–{MaxLength} visible ASCII characters.", nameof(value));
        }

        if (Value is not null)
        {
            throw new InvalidOperationException("The idempotency key is already set for this scope.");
        }

        Value = value;
    }

    public void MarkReplayed() => Replayed = true;
}
