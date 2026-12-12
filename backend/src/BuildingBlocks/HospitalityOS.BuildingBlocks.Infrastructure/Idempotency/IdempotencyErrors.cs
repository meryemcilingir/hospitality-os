using HospitalityOS.BuildingBlocks.Results;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Idempotency;

/// <summary>Answers of the idempotency behaviour (rule E5).</summary>
public static class IdempotencyErrors
{
    public static readonly Error KeyRequired = Error.Validation(
        "idempotency.key_required",
        "This request must carry an Idempotency-Key header.");

    public static readonly Error KeyInvalid = Error.Validation(
        "idempotency.key_invalid",
        "The Idempotency-Key header must be 1–128 visible ASCII characters.");

    /// <summary>The same key was used before for a different request (422).</summary>
    public static readonly Error KeyReused = Error.BusinessRule(
        "idempotency.key_reused",
        "This Idempotency-Key was already used for a different request.");

    /// <summary>A request with the same key is still running (409); retry later to get its result.</summary>
    public static readonly Error RequestInProgress = Error.Conflict(
        "idempotency.request_in_progress",
        "A request with this Idempotency-Key is still being processed.");
}
