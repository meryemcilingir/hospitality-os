using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.Housekeeping.Domain;

internal enum InspectionResult
{
    Passed,
    Failed,
}

/// <summary>A supervisor's inspection of a completed task (entities.md); one per task.</summary>
internal sealed class Inspection
{
    public const int NotesMaxLength = 500;

    private Inspection()
    {
    }

    public Guid Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public Guid CleaningTaskId { get; private set; }

    public UserId InspectorId { get; private set; }

    public InspectionResult Result { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset InspectedAt { get; private set; }

    public static Inspection Record(CleaningTask task, UserId inspector, InspectionResult result, string? notes, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(task);
        return new()
        {
            Id = Guid.CreateVersion7(now),
            TenantId = task.TenantId,
            PropertyId = task.PropertyId,
            CleaningTaskId = task.Id,
            InspectorId = inspector,
            Result = result,
            Notes = notes,
            InspectedAt = now,
        };
    }
}
