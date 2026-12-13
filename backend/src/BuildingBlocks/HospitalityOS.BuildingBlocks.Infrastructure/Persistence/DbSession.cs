using System.Data.Common;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// The unit of work of one DI scope (HTTP request, message, job): one <see cref="NpgsqlConnection"/> of the
/// application role and at most one transaction on it. Every module <see cref="DbContext"/> of the scope uses this
/// connection and is enlisted in the transaction, which is what lets the two transactional exceptions of ADR-0004
/// share one transaction without distributed transactions.
/// </summary>
/// <remarks>
/// <see cref="BeginAsync"/> fails closed: without a tenant context it throws before a connection is opened. The tenant is
/// written with <c>SET LOCAL</c> semantics (<see cref="TenantSessionVariable"/>) right after <c>BEGIN</c>. The sign-in
/// flow uses <see cref="BeginTenantlessAsync"/> and <see cref="ActAsUserAsync"/> instead (ADR-0013).
/// </remarks>
public sealed class DbSession(NpgsqlDataSource dataSource, ITenantContext tenantContext) : IAsyncDisposable
{
    private readonly List<DbContext> _contexts = [];
    private readonly List<Func<Task>> _afterCommit = [];
    private NpgsqlConnection? _connection;
    private NpgsqlTransaction? _transaction;
    private bool _disposed;

    /// <summary>The scope's connection; opened by <see cref="BeginAsync"/>. Module DbContexts are configured with it.</summary>
    public NpgsqlConnection Connection
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _connection ??= dataSource.CreateConnection();
        }
    }

    /// <summary>The active transaction, or <see langword="null"/> outside a unit of work.</summary>
    public NpgsqlTransaction? CurrentTransaction => _transaction;

    /// <summary>
    /// <see langword="true"/> while a tenant-less unit of work (<see cref="BeginTenantlessAsync"/>) is active.
    /// </summary>
    public bool IsTenantless { get; private set; }

    /// <summary>
    /// The user set by <see cref="ActAsUserAsync"/> in the active tenant-less unit of work, else <see langword="null"/>.
    /// Module query filters mirror the <c>own_rows_read</c> policies with it.
    /// </summary>
    public UserId? ActingUserId { get; private set; }

    /// <summary>
    /// Opens the connection, begins a transaction and sets <c>app.tenant_id</c>. Dispose the returned handle to end
    /// it; only <see cref="DbSessionTransaction.CommitAsync"/> commits, everything else rolls back.
    /// </summary>
    /// <exception cref="MissingTenantContextException">No tenant context in this scope (fail closed, T1).</exception>
    /// <exception cref="InvalidOperationException">A unit of work is already active (no nesting).</exception>
    public Task<DbSessionTransaction> BeginAsync(TransactionMode mode, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        EnsureNoActiveUnitOfWork();

        // Fail closed before touching the database.
        var tenantId = tenantContext.RequireTenantId();
        return BeginCoreAsync(mode, tenantId, cancellationToken);
    }

    /// <summary>
    /// Begins a unit of work <b>without</b> <c>app.tenant_id</c>, for <c>ITenantlessRequest</c>s only (ADR-0013): every
    /// tenant table shows no row, even when the scope has a tenant context. Tenant-less tables (users, sessions) are
    /// usable; <see cref="ActAsUserAsync"/> additionally reveals the verified user's own memberships and role assignments.
    /// </summary>
    /// <exception cref="InvalidOperationException">A unit of work is already active (no nesting).</exception>
    public Task<DbSessionTransaction> BeginTenantlessAsync(TransactionMode mode, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        EnsureNoActiveUnitOfWork();
        return BeginCoreAsync(mode, null, cancellationToken);
    }

    /// <summary>
    /// Sets <c>app.user_id</c> for the rest of the active tenant-less unit of work. Call it only after the handler has
    /// verified the user (password, refresh token or access token): from then on row-level security shows that user's
    /// own rows of user-owned tenant tables, for reading only. Once per unit of work.
    /// </summary>
    /// <exception cref="InvalidOperationException">No tenant-less unit of work is active, or a user is already set.</exception>
    public async Task ActAsUserAsync(UserId userId, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_transaction is null || !IsTenantless)
        {
            throw new InvalidOperationException("ActAsUserAsync is only allowed inside a tenant-less unit of work (ITenantlessRequest).");
        }

        if (ActingUserId is not null)
        {
            throw new InvalidOperationException("The acting user is already set for this unit of work and cannot change.");
        }

        if (userId.Value == Guid.Empty)
        {
            throw new ArgumentException("The user id must not be empty.", nameof(userId));
        }

        await UserSessionVariable.ApplyAsync(Connection, _transaction, userId, cancellationToken).ConfigureAwait(false);
        ActingUserId = userId;
    }

    /// <summary>
    /// Runs <paramref name="action"/> after the active unit of work commits — never after a rollback (realtime hints are
    /// sent only once the read model they describe is visible, realtime.md §6). Outside a unit of work it runs at once.
    /// A failing action does not fail the committed unit of work: it is ignored (hints are best effort; the API is the truth).
    /// </summary>
    public Task AfterCommitAsync(Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (_transaction is null)
        {
            return action();
        }

        _afterCommit.Add(action);
        return Task.CompletedTask;
    }

    private void EnsureNoActiveUnitOfWork()
    {
        if (_transaction is not null)
        {
            throw new InvalidOperationException(
                "A unit of work is already active in this scope. Nested dispatching is not supported: an orchestrator " +
                "step runs in its own scope (docs/01-architecture/messaging-and-consistency.md).");
        }
    }

    private async Task<DbSessionTransaction> BeginCoreAsync(TransactionMode mode, TenantId? tenantId, CancellationToken cancellationToken)
    {
        var connection = Connection;
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }

        var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (tenantId is { } tenant)
            {
                await TenantSessionVariable.ApplyAsync(connection, transaction, tenant, mode, cancellationToken).ConfigureAwait(false);
            }
            else if (mode == TransactionMode.ReadOnly)
            {
                await TenantSessionVariable.ApplyReadOnlyAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            await transaction.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        _transaction = transaction;
        IsTenantless = tenantId is null;
        foreach (var context in _contexts)
        {
            context.Database.UseTransaction(transaction);
        }

        return new DbSessionTransaction(this);
    }

    /// <summary>Called for every module DbContext created in this scope; enlists it in the active transaction, now or later.</summary>
    internal void Track(DbContext context)
    {
        _contexts.Add(context);
        if (_transaction is not null)
        {
            context.Database.UseTransaction(_transaction);
        }
    }

    internal async Task CompleteAsync(bool commit, CancellationToken cancellationToken)
    {
        var transaction = _transaction ?? throw new InvalidOperationException("No unit of work is active.");
        var committed = false;
        Func<Task>[] actions;
        try
        {
            if (commit)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                committed = true;
            }
            else
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _transaction = null;
            IsTenantless = false;
            ActingUserId = null;
            foreach (var context in _contexts)
            {
                context.Database.UseTransaction(null);
            }

            await transaction.DisposeAsync().ConfigureAwait(false);
            actions = [.. _afterCommit];
            _afterCommit.Clear();
        }

        if (committed)
        {
            foreach (var action in actions)
            {
                try
                {
                    await action().ConfigureAwait(false);
                }
#pragma warning disable CA1031 // Best-effort hints after the commit must not turn a committed unit of work into a failure.
                catch (Exception)
#pragma warning restore CA1031
                {
                }
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_transaction is not null)
        {
            // Rollback via dispose; the connection goes back to the pool without the transaction-local tenant.
            await _transaction.DisposeAsync().ConfigureAwait(false);
            _transaction = null;
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync().ConfigureAwait(false);
        }
    }
}

/// <summary>Handle of an active unit of work. Dispose without <see cref="CommitAsync"/> rolls back.</summary>
public sealed class DbSessionTransaction : IAsyncDisposable
{
    private readonly DbSession _session;
    private bool _completed;

    internal DbSessionTransaction(DbSession session) => _session = session;

    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_completed, this);
        _completed = true;
        await _session.CompleteAsync(commit: true, cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (_completed)
        {
            return;
        }

        _completed = true;
        try
        {
            // Rollback must happen even when the request was cancelled.
            await _session.CompleteAsync(commit: false, CancellationToken.None).ConfigureAwait(false);
        }
        catch (DbException)
        {
            // The connection is broken (that is usually why we are rolling back): PostgreSQL discards the transaction
            // with the session, and the scope disposes the connection. Swallowing keeps the original exception visible.
        }
    }
}
