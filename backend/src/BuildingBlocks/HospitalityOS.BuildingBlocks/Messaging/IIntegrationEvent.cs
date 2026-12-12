namespace HospitalityOS.BuildingBlocks.Messaging;

/// <summary>
/// An integration event: a public contract in <c>&lt;Module&gt;.Contracts/IntegrationEvents</c>, written to the
/// publishing module's outbox in the same transaction as the state change (rule E1) and delivered asynchronously
/// (docs/02-domain/domain-events.md). The record holds only the event data; the envelope (ids, tenant, correlation,
/// causation, actor, time) is added by the publisher (rule E4).
/// </summary>
/// <remarks>
/// <see cref="EventType"/> is <c>&lt;module&gt;.&lt;kebab-past-tense&gt;</c>; its module prefix names the schema whose
/// outbox stores the event. Changes are additive only; a breaking change is a new event type (ADR-0003).
/// </remarks>
public interface IIntegrationEvent
{
    static abstract string EventType { get; }

    static abstract int SchemaVersion { get; }
}
