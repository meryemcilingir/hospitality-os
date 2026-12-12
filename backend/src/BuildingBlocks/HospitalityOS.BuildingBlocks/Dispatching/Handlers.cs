using HospitalityOS.BuildingBlocks.Results;

namespace HospitalityOS.BuildingBlocks.Dispatching;

/// <summary>Common shape of command and query handlers; the dispatcher resolves handlers by this interface.</summary>
public interface IRequestHandler<in TRequest, TResult>
    where TRequest : IRequest<TResult>
    where TResult : Result
{
    Task<TResult> HandleAsync(TRequest request, CancellationToken cancellationToken);
}

/// <summary>Handles one command. Exactly one handler per command type (checked at registration).</summary>
public interface ICommandHandler<in TCommand, TResult> : IRequestHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>
    where TResult : Result;

/// <summary>Handles one query. Exactly one handler per query type (checked at registration).</summary>
public interface IQueryHandler<in TQuery, TResult> : IRequestHandler<TQuery, TResult>
    where TQuery : IQuery<TResult>
    where TResult : Result;
