namespace HospitalityOS.BuildingBlocks.Idempotency;

/// <summary>
/// Marks a command that must carry an idempotency key (rule E5; conventions.md §3 lists the endpoints): create
/// reservation, walk-in, check-in, check-out, post charge, record payment, reverse entry, place order, confirm tool
/// invocation. The dispatcher's idempotency behaviour executes it at most once per tenant and key for 24 hours.
/// </summary>
/// <remarks>The command's result value must round-trip through System.Text.Json: a replay returns the stored copy.</remarks>
#pragma warning disable CA1040 // Marker interface: the idempotency behaviour is constrained to it.
public interface IIdempotentCommand;
#pragma warning restore CA1040
