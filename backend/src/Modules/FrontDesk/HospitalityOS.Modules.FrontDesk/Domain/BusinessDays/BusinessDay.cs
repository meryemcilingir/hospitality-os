using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.FrontDesk.Domain.BusinessDays;

/// <summary>State of the business day.</summary>
internal enum BusinessDayStatus
{
    Open,

    /// <summary>Night audit runs; check-ins, walk-ins and check-outs wait (F9 step 1).</summary>
    Auditing,
}

/// <summary>
/// The property's business date (data-and-persistence.md §3; entities.md, FrontDesk). Starts at the property's local
/// calendar date when first needed; changes only through a completed night audit and never moves backward (F8).
/// </summary>
internal sealed class BusinessDay
{
    private BusinessDay()
    {
    }

    public PropertyId PropertyId { get; private set; }

    public TenantId TenantId { get; private set; }

    public DateOnly Date { get; private set; }

    public BusinessDayStatus Status { get; private set; }

    /// <summary>PostgreSQL <c>xmin</c>: a second night audit start loses (data-and-persistence.md §4.3).</summary>
    public uint RowVersion { get; private set; }

    public bool IsOpen => Status == BusinessDayStatus.Open;

    /// <summary>F9 step 1: lock the day for the audit.</summary>
    public void StartAudit()
    {
        if (Status != BusinessDayStatus.Open)
        {
            throw new InvalidOperationException("The business day is already being audited.");
        }

        Status = BusinessDayStatus.Auditing;
    }

    /// <summary>F8, F9 step 5: the next business date; only forward, only from an audit.</summary>
    public void Advance()
    {
        if (Status != BusinessDayStatus.Auditing)
        {
            throw new InvalidOperationException("The business date advances only through a night audit (F8).");
        }

        Date = Date.AddDays(1);
        Status = BusinessDayStatus.Open;
    }
}
