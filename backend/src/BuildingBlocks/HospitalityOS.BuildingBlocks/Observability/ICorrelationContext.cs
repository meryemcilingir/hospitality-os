namespace HospitalityOS.BuildingBlocks.Observability;

/// <summary>
/// The correlation id of the current scope (rule E4): from <c>X-Correlation-Id</c> for HTTP requests, from the message
/// envelope for consumers. Audit entries and integration events carry it.
/// </summary>
public interface ICorrelationContext
{
    string? CorrelationId { get; }

    /// <summary>The event (or command) that directly caused the current work; set when handling an integration event.</summary>
    Guid? CausationId { get; }
}

/// <summary>Scoped <see cref="ICorrelationContext"/>; set once by infrastructure (correlation middleware, consumer).</summary>
public sealed class CorrelationContext : ICorrelationContext
{
    public string? CorrelationId { get; private set; }

    public Guid? CausationId { get; private set; }

    public void SetCausation(Guid causationId) => CausationId = causationId;

    public void Set(string correlationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(correlationId);
        if (CorrelationId is not null && CorrelationId != correlationId)
        {
            throw new InvalidOperationException("The correlation id is already set for this scope.");
        }

        CorrelationId = correlationId;
    }
}
