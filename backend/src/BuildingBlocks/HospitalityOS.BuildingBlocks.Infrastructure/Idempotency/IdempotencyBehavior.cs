using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Idempotency;
using HospitalityOS.BuildingBlocks.Results;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Idempotency;

/// <summary>
/// Rule E5 for <see cref="IIdempotentCommand"/>s (task 0.9). Runs <b>inside</b> the transaction behaviour, so the
/// stored result commits or rolls back together with the command's state change:
/// no key → 400; same key running → 409; same key, other request → 422; same key and request → the stored result
/// (handler not called); otherwise the handler runs and a successful result is stored for 24 hours. A failure is not
/// stored: it rolled back, so the same key may be retried.
/// </summary>
internal sealed class IdempotencyBehavior<TRequest, TResult>(IdempotencyStore store, IdempotencyKey key) : IPipelineBehavior<TRequest, TResult>
    where TRequest : ICommand<TResult>, IIdempotentCommand
    where TResult : Result
{
    private static readonly string _requestType = typeof(TRequest).FullName!;

    public async Task<TResult> HandleAsync(TRequest request, Func<CancellationToken, Task<TResult>> continuation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(continuation);
        if (key.Value is not { } idempotencyKey)
        {
            return ResultFactory.Failure<TResult>(IdempotencyErrors.KeyRequired);
        }

        var hash = RequestSerializer.Hash(request);
        var claim = await store.ClaimAsync(idempotencyKey, _requestType, hash, cancellationToken).ConfigureAwait(false);
        switch (claim.Kind)
        {
            case IdempotencyClaimKind.InProgress:
                return ResultFactory.Failure<TResult>(IdempotencyErrors.RequestInProgress);
            case IdempotencyClaimKind.Mismatch:
                return ResultFactory.Failure<TResult>(IdempotencyErrors.KeyReused);
            case IdempotencyClaimKind.Replay:
                key.MarkReplayed();
                return ResultSerializer<TResult>.Deserialize(claim.Response!);
        }

        var result = await continuation(cancellationToken).ConfigureAwait(false);
        if (result.IsSuccess)
        {
            await store.CompleteAsync(idempotencyKey, _requestType, hash, ResultSerializer<TResult>.Serialize(result), cancellationToken)
                .ConfigureAwait(false);
        }

        return result;
    }
}
