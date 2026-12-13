using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HospitalityOS.BuildingBlocks.Tests.Persistence;

public sealed class PostgresErrorsTests
{
    private static readonly PostgresException _deadlock = new("deadlock detected", "ERROR", "ERROR", PostgresErrorCodes.DeadlockDetected);

    [Fact]
    public void Finds_the_sql_state_inside_a_DbUpdateException() =>
        Assert.Equal(PostgresErrorCodes.DeadlockDetected, PostgresErrors.SqlStateOf(new DbUpdateException("save failed", _deadlock)));

    [Fact]
    public void Finds_the_sql_state_when_the_execution_strategy_wraps_a_transient_failure()
    {
        // Npgsql's execution strategy wraps transient errors (40P01) once more.
        var wrapped = new InvalidOperationException("An exception has been raised that is likely due to a transient failure.", new DbUpdateException("save failed", _deadlock));

        Assert.True(PostgresErrors.Is(wrapped, PostgresErrorCodes.ExclusionViolation, PostgresErrorCodes.DeadlockDetected));
    }

    [Fact]
    public void Other_errors_have_no_sql_state() =>
        Assert.Null(PostgresErrors.SqlStateOf(new InvalidOperationException("not a database error")));
}
