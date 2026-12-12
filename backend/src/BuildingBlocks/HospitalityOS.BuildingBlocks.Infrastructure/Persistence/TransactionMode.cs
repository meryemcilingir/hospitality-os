namespace HospitalityOS.BuildingBlocks.Infrastructure.Persistence;

/// <summary>How the unit of work opens its transaction.</summary>
public enum TransactionMode
{
    /// <summary>Commands: <c>READ WRITE</c>.</summary>
    ReadWrite,

    /// <summary>Queries: <c>READ ONLY</c>; any write fails in PostgreSQL (SQLSTATE 25006).</summary>
    ReadOnly,
}
