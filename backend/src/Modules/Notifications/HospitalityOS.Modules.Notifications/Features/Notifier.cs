using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Realtime;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Identity.Contracts;
using HospitalityOS.Modules.Notifications.Contracts;
using HospitalityOS.Modules.Notifications.Domain;
using HospitalityOS.Modules.Notifications.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Notifications.Features;

/// <summary>
/// Stores notifications for their recipients and tells each recipient's devices (user group, after the commit). Recipients
/// come from Identity by permission (owner, 2026-12-15: whoever the matrix allows to act, e.g. everyone who may reassign
/// rooms for a conflict) or are a single user named by the event. Idempotent per source event and recipient.
/// </summary>
internal sealed class Notifier(
    NotificationsDbContext db,
    IIdentityApi identity,
    IPropertySetupApi setup,
    IRealtimeNotifier realtime,
    IClock clock)
{
    public async Task ToPermissionAsync(IntegrationEventContext context, string permission, string kind, string severity, Dictionary<string, string> parameters, string? link, CancellationToken cancellationToken)
    {
        var recipients = await identity.ListWithPermissionAsync(permission, cancellationToken);
        await ToUsersAsync(context, [.. recipients.Select(recipient => recipient.Id)], kind, severity, parameters, link, cancellationToken);
    }

    public async Task ToUsersAsync(IntegrationEventContext context, IReadOnlyCollection<UserId> recipients, string kind, string severity, Dictionary<string, string> parameters, string? link, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is not { } propertyId || recipients.Count == 0)
        {
            return;
        }

        var already = (await db.Notifications.Where(row => row.SourceEventId == context.EventId).Select(row => row.RecipientId).ToListAsync(cancellationToken)).ToHashSet();
        var created = new List<Notification>();
        foreach (var recipient in recipients.Distinct().Where(recipient => !already.Contains(recipient)))
        {
            var notification = Notification.Create(context.TenantId, propertyId, recipient, kind, severity, new Dictionary<string, string>(parameters), link, context.EventId, clock.UtcNow);
            db.Notifications.Add(notification);
            created.Add(notification);
        }

        await db.SaveChangesAsync(cancellationToken);
        foreach (var notification in created)
        {
            await realtime.NotifyUserAsync(notification.RecipientId, new RealtimeMessage(NotificationsMessageTypes.Created, new { id = notification.Id, kind = notification.Kind }), cancellationToken);
        }
    }

    /// <summary>The room's number for the text, or an empty string when the room is unknown.</summary>
    public async Task<string> RoomNumberAsync(PropertyId propertyId, Guid? roomId, CancellationToken cancellationToken)
    {
        if (roomId is not { } id)
        {
            return string.Empty;
        }

        var room = new RoomId(id);
        return (await setup.GetRoomsAsync(propertyId, cancellationToken)).FirstOrDefault(candidate => candidate.Id == room)?.Number ?? string.Empty;
    }
}
