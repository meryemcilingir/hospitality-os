namespace HospitalityOS.BuildingBlocks.Messaging;

/// <summary>
/// Writes an integration event to the outbox of its module inside the current unit of work (rule E1): it is delivered
/// only if the command commits. Call it from command handlers and event consumers, never outside a unit of work.
/// </summary>
public interface IIntegrationEventPublisher
{
    /// <returns>The event id (uuid v7).</returns>
    Task<Guid> PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken)
        where TEvent : class, IIntegrationEvent;
}
