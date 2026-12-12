using HospitalityOS.BuildingBlocks.Results;

namespace HospitalityOS.BuildingBlocks.Dispatching;

/// <summary>
/// Cross-cutting step around a handler (logging, validation; transaction and idempotency follow in tasks 0.6/0.9).
/// Behaviours run in registration order; each one decides whether to call <c>continuation</c>.
/// </summary>
/// <remarks>
/// A behaviour constrained to <see cref="ICommand{TResult}"/> applies to commands only: the DI container skips open
/// generic registrations whose constraints do not match the request type.
/// </remarks>
public interface IPipelineBehavior<in TRequest, TResult>
    where TRequest : IRequest<TResult>
    where TResult : Result
{
    Task<TResult> HandleAsync(TRequest request, Func<CancellationToken, Task<TResult>> continuation, CancellationToken cancellationToken);
}
