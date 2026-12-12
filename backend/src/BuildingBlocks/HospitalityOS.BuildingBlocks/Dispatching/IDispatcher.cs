using HospitalityOS.BuildingBlocks.Results;

namespace HospitalityOS.BuildingBlocks.Dispatching;

/// <summary>
/// Sends a command or query through the pipeline to its single handler (ADR-0008). Endpoints, consumers and
/// orchestrators use it; handlers never call each other directly.
/// </summary>
public interface IDispatcher
{
    Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken)
        where TResult : Result;

    Task<TResult> QueryAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken)
        where TResult : Result;
}
