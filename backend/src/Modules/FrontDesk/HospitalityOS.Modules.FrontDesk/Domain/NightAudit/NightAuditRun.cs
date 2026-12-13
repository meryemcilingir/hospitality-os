using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.FrontDesk.Domain.NightAudit;

internal enum NightAuditStatus
{
    Running,
    Failed,
    Completed,
}

internal enum NightAuditStepStatus
{
    Pending,
    Completed,
    Failed,
}

/// <summary>
/// One night audit of a business date (F9, minimal): five steps, each its own transaction, persisted so a failed audit
/// resumes where it stopped (messaging-and-consistency.md §1, orchestrated processes). One run per (property, date).
/// </summary>
internal sealed class NightAuditRun
{
    public const int ErrorMaxLength = 500;

    public static readonly IReadOnlyList<string> StepNames =
        ["LockBusinessDay", "MarkNoShows", "PostRoomCharges", "SnapshotDailyFigures", "AdvanceBusinessDate"];

    private readonly List<NightAuditStep> _steps = [];

    private NightAuditRun()
    {
    }

    public Guid Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public DateOnly BusinessDate { get; private set; }

    public NightAuditStatus Status { get; private set; }

    public UserId? StartedBy { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public string? LastError { get; private set; }

    public IReadOnlyList<NightAuditStep> Steps => _steps;

    /// <summary>Step 1 is done by creating the run (the business day is locked in the same transaction).</summary>
    public static NightAuditRun Start(TenantId tenantId, PropertyId propertyId, DateOnly businessDate, UserId? by, DateTimeOffset now)
    {
        var run = new NightAuditRun
        {
            Id = Guid.CreateVersion7(now),
            TenantId = tenantId,
            PropertyId = propertyId,
            BusinessDate = businessDate,
            Status = NightAuditStatus.Running,
            StartedBy = by,
            StartedAt = now,
        };
        run._steps.AddRange(StepNames.Select((name, index) => NightAuditStep.Create(tenantId, run.Id, index + 1, name)));
        run._steps[0].Complete("Business day locked", now);
        return run;
    }

    public NightAuditStep Step(int number) => _steps.Single(step => step.Number == number);

    public void Resume()
    {
        if (Status == NightAuditStatus.Failed)
        {
            Status = NightAuditStatus.Running;
            LastError = null;
        }
    }

    public void Fail(int number, string error)
    {
        var message = error.Length > ErrorMaxLength ? error[..ErrorMaxLength] : error;
        Step(number).Fail(message);
        Status = NightAuditStatus.Failed;
        LastError = message;
    }

    public void CompleteStep(int number, string result, DateTimeOffset now)
    {
        Step(number).Complete(result, now);
        if (_steps.All(step => step.Status == NightAuditStepStatus.Completed))
        {
            Status = NightAuditStatus.Completed;
            CompletedAt = now;
        }
    }
}

/// <summary>A persisted step of a night audit run.</summary>
internal sealed class NightAuditStep
{
    private NightAuditStep()
    {
        Name = string.Empty;
    }

    public TenantId TenantId { get; private set; }

    public Guid RunId { get; private set; }

    public int Number { get; private set; }

    public string Name { get; private set; }

    public NightAuditStepStatus Status { get; private set; }

    public string? Result { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    internal static NightAuditStep Create(TenantId tenantId, Guid runId, int number, string name) =>
        new() { TenantId = tenantId, RunId = runId, Number = number, Name = name, Status = NightAuditStepStatus.Pending };

    internal void Complete(string result, DateTimeOffset now)
    {
        Status = NightAuditStepStatus.Completed;
        Result = result;
        CompletedAt = now;
    }

    internal void Fail(string error)
    {
        Status = NightAuditStepStatus.Failed;
        Result = error;
    }
}
