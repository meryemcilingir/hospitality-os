using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Results;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Innermost behaviour for commands: runs the handler in a read-write unit of work with <c>app.tenant_id</c> set.
/// Commits only a successful <see cref="Result"/>; a business failure or an exception rolls back everything the
/// handler wrote (and, from task 0.8, its outbox rows).
/// </summary>
internal sealed class CommandTransactionBehavior<TRequest, TResult>(DbSession session) : IPipelineBehavior<TRequest, TResult>
    where TRequest : ICommand<TResult>
    where TResult : Result
{
    public Task<TResult> HandleAsync(TRequest request, Func<CancellationToken, Task<TResult>> continuation, CancellationToken cancellationToken) =>
        UnitOfWork.RunAsync(session, TransactionMode.ReadWrite, continuation, cancellationToken);
}

/// <summary>
/// Innermost behaviour for queries: a read-only transaction, needed because <c>SET LOCAL</c> only exists inside a
/// transaction (docs/01-architecture/multi-tenancy.md §4). A query that tries to write fails in PostgreSQL.
/// </summary>
internal sealed class QueryTransactionBehavior<TRequest, TResult>(DbSession session) : IPipelineBehavior<TRequest, TResult>
    where TRequest : IQuery<TResult>
    where TResult : Result
{
    public Task<TResult> HandleAsync(TRequest request, Func<CancellationToken, Task<TResult>> continuation, CancellationToken cancellationToken) =>
        UnitOfWork.RunAsync(session, TransactionMode.ReadOnly, continuation, cancellationToken);
}

internal static class UnitOfWork
{
    public static async Task<TResult> RunAsync<TResult>(
        DbSession session,
        TransactionMode mode,
        Func<CancellationToken, Task<TResult>> continuation,
        CancellationToken cancellationToken)
        where TResult : Result
    {
        ArgumentNullException.ThrowIfNull(continuation);

        await using var transaction = await session.BeginAsync(mode, cancellationToken).ConfigureAwait(false);
        var result = await continuation(cancellationToken).ConfigureAwait(false);
        if (result.IsSuccess)
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }

        // Not committed → rolled back when the handle is disposed.
        return result;
    }
}
