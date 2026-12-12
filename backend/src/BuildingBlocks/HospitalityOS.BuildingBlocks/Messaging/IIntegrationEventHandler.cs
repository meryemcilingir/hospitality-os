using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.BuildingBlocks.Messaging;

/// <summary>
/// The envelope of the event being handled (rule E4). The consumer runs in the event's tenant context (rule T4).
/// </summary>
public sealed record IntegrationEventContext(
    Guid EventId,
    string EventType,
    int SchemaVersion,
    TenantId TenantId,
    PropertyId? PropertyId,
    string? CorrelationId,
    Guid? CausationId,
    string ActorType,
    Guid? ActorId,
    DateTimeOffset OccurredAt);

/// <summary>
/// Consumes one integration event type. Runs in its own unit of work with the event's tenant context; the inbox entry
/// (rule E2) is written in the same transaction, so each consumer processes each event effectively once. Throwing
/// rolls back and schedules a retry (rule E3); events published while handling carry this event as causation.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Naming",
    "CA1711:Identifiers should not have incorrect suffix",
    Justification = "Name fixed by messaging-and-consistency.md §3; not a .NET event handler delegate.")]
public interface IIntegrationEventHandler<in TEvent>
    where TEvent : class, IIntegrationEvent
{
    Task HandleAsync(TEvent integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken);
}
