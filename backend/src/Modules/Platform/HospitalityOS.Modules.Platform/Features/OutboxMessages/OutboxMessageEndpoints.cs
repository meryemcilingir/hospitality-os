using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Results;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace HospitalityOS.Modules.Platform.Features.OutboxMessages;

/// <summary>
/// The platform's "Failed events" administration (messaging-and-consistency.md §3, rule E3): list failed messages of
/// every tenant and replay one. Platform administrators only (<c>platform.outbox.manage</c>, no tenant context);
/// served by <see cref="IOutboxAdministration"/> with the platform role, not by a tenant unit of work.
/// </summary>
internal static class OutboxMessageEndpoints
{
    public const int MaxListed = 200;

    public static readonly Error NotFound = Error.NotFound("outbox.message_not_found", "No outbox message with this id exists.");

    public static readonly Error NotFailed = Error.Conflict("outbox.message_not_failed", "Only failed messages can be replayed.");

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/outbox-messages").WithTags("Outbox");

        // GET /api/outbox-messages — failed messages, oldest first (at most 200).
        group.MapGet(
                string.Empty,
                async (IOutboxAdministration outbox, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await outbox.ListFailedAsync(MaxListed, cancellationToken)))
            .WithName("ListFailedOutboxMessages")
            .RequirePermission(Permissions.Platform.OutboxManage);

        // POST /api/outbox-messages/{id}/replay — 204, 404 or 409.
        group.MapPost(
                "/{id:guid}/replay",
                async (Guid id, IOutboxAdministration outbox, CancellationToken cancellationToken) =>
                    await outbox.ReplayAsync(id, cancellationToken) switch
                    {
                        OutboxReplayResult.Replayed => Result.Success().ToHttpResult(),
                        OutboxReplayResult.NotFound => Result.Failure(NotFound).ToHttpResult(),
                        _ => Result.Failure(NotFailed).ToHttpResult(),
                    })
            .WithName("ReplayOutboxMessage")
            .RequirePermission(Permissions.Platform.OutboxManage);
    }
}
