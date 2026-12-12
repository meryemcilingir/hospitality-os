using System.Data.Common;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// <c>SET LOCAL app.tenant_id</c> for transactions that EF Core starts itself — e.g. <c>SaveChanges</c> of a module
/// DbContext used outside the dispatcher (seeding, a background job). Transactions of the dispatcher's unit of work
/// are started by <see cref="DbSession"/>, which applies the same <see cref="TenantSessionVariable"/>.
/// </summary>
/// <remarks>
/// Fails closed: without a tenant context, <c>BEGIN</c> is never sent. Starting an own EF transaction while the scope's
/// unit of work is active is a bug (the context would leave the shared transaction), so it throws too.
/// </remarks>
internal sealed class TenantTransactionInterceptor(ITenantContext tenantContext, DbSession session) : DbTransactionInterceptor
{
    public override InterceptionResult<DbTransaction> TransactionStarting(
        DbConnection connection,
        TransactionStartingEventData eventData,
        InterceptionResult<DbTransaction> result)
    {
        EnsureCanStart();
        return result;
    }

    public override ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
        DbConnection connection,
        TransactionStartingEventData eventData,
        InterceptionResult<DbTransaction> result,
        CancellationToken cancellationToken = default)
    {
        EnsureCanStart();
        return ValueTask.FromResult(result);
    }

    public override DbTransaction TransactionStarted(DbConnection connection, TransactionEndEventData eventData, DbTransaction result)
    {
        ArgumentNullException.ThrowIfNull(result);
        TenantSessionVariable.Apply(connection, result, tenantContext.RequireTenantId(), TransactionMode.ReadWrite);
        return result;
    }

    public override async ValueTask<DbTransaction> TransactionStartedAsync(
        DbConnection connection,
        TransactionEndEventData eventData,
        DbTransaction result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        await TenantSessionVariable.ApplyAsync(connection, result, tenantContext.RequireTenantId(), TransactionMode.ReadWrite, cancellationToken)
            .ConfigureAwait(false);
        return result;
    }

    private void EnsureCanStart()
    {
        tenantContext.RequireTenantId();
        if (session.CurrentTransaction is not null)
        {
            throw new InvalidOperationException(
                "A DbContext tried to start its own transaction while the scope's unit of work is active. Module " +
                "DbContexts must be resolved from DI so DbSession enlists them in the shared transaction.");
        }
    }
}
