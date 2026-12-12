using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Rejects every command of a module DbContext that does not run inside a transaction. Outside a transaction
/// <c>app.tenant_id</c> is not set, so RLS would silently return zero rows; failing loudly points at the missing
/// unit of work instead (docs/01-architecture/multi-tenancy.md §4, "every tenant-scoped DB access runs inside a
/// transaction").
/// </summary>
internal sealed class TransactionRequiredInterceptor : DbCommandInterceptor
{
    public static readonly TransactionRequiredInterceptor Instance = new();

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        EnsureTransaction(command);
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        EnsureTransaction(command);
        return ValueTask.FromResult(result);
    }

    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    {
        EnsureTransaction(command);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        EnsureTransaction(command);
        return ValueTask.FromResult(result);
    }

    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    {
        EnsureTransaction(command);
        return result;
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result,
        CancellationToken cancellationToken = default)
    {
        EnsureTransaction(command);
        return ValueTask.FromResult(result);
    }

    private static void EnsureTransaction(DbCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Transaction is null)
        {
            throw new InvalidOperationException(
                "Tenant-scoped database access outside a transaction. Run it through the dispatcher (its transaction " +
                "behaviour opens the unit of work) or begin one with DbSession.BeginAsync.");
        }
    }
}
