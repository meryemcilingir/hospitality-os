using HospitalityOS.BuildingBlocks.Observability;
using HospitalityOS.BuildingBlocks.Realtime;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using Microsoft.AspNetCore.SignalR;

namespace HospitalityOS.Api.Realtime;

/// <summary>What a client receives (realtime.md §4).</summary>
internal sealed record RealtimeEnvelope(string Type, long? Sequence, DateTimeOffset OccurredAt, string? CorrelationId, object Data);

/// <summary>
/// <see cref="IRealtimeNotifier"/> over <see cref="OperationsHub"/>. The target group always comes from the scope's
/// tenant context (fails closed without one), so a caller can only reach its own tenant and property (T3).
/// </summary>
internal sealed class SignalRRealtimeNotifier(
    IHubContext<OperationsHub> hub,
    ITenantContext tenantContext,
    ICorrelationContext correlation,
    IClock clock)
    : IRealtimeNotifier
{
    public Task NotifyPropertyAsync(RealtimeMessage message, CancellationToken cancellationToken)
    {
        var (tenant, property) = Scope();
        return SendAsync(RealtimeGroups.Property(tenant, property), message, cancellationToken);
    }

    public Task NotifyBoardAsync(RealtimeMessage message, CancellationToken cancellationToken)
    {
        var (tenant, property) = Scope();
        return SendAsync(RealtimeGroups.Board(tenant, property), message, cancellationToken);
    }

    public Task NotifyUserAsync(UserId userId, RealtimeMessage message, CancellationToken cancellationToken)
    {
        var (tenant, property) = Scope();
        return SendAsync(RealtimeGroups.User(tenant, property, userId), message, cancellationToken);
    }

    private (TenantId Tenant, PropertyId Property) Scope() =>
        (tenantContext.RequireTenantId(),
         tenantContext.PropertyId ?? throw new InvalidOperationException("Realtime messages are property-scoped; the tenant context has no property."));

    private Task SendAsync(string group, RealtimeMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var envelope = new RealtimeEnvelope(message.Type, message.Sequence, clock.UtcNow, correlation.CorrelationId, message.Data);
        return hub.Clients.Group(group).SendAsync(OperationsHub.MessageMethod, envelope, cancellationToken);
    }
}
