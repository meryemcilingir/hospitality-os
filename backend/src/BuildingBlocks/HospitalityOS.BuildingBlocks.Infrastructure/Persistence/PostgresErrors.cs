using Npgsql;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Finds the PostgreSQL error behind an EF Core exception. The error can be wrapped twice: in a
/// <c>DbUpdateException</c>, and — for errors Npgsql classifies as transient, such as a deadlock (40P01) — again in an
/// <c>InvalidOperationException</c> raised by the execution strategy ("likely due to a transient failure").
/// </summary>
public static class PostgresErrors
{
    /// <summary>The SQLSTATE of the first <see cref="PostgresException"/> in the inner-exception chain, or <see langword="null"/>.</summary>
    public static string? SqlStateOf(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres)
            {
                return postgres.SqlState;
            }
        }

        return null;
    }

    /// <summary>Whether the chain holds a PostgreSQL error with one of <paramref name="sqlStates"/>.</summary>
    public static bool Is(Exception exception, params string[] sqlStates) =>
        SqlStateOf(exception) is { } state && sqlStates.Contains(state, StringComparer.Ordinal);
}
