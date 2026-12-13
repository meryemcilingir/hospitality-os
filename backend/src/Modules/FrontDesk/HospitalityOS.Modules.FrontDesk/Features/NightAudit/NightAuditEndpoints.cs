using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.FrontDesk.Domain.NightAudit;
using HospitalityOS.Modules.FrontDesk.Features.Common;
using HospitalityOS.Modules.FrontDesk.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.FrontDesk.Features.NightAudit;

internal sealed record NightAuditResponse(
    Guid Id,
    DateOnly BusinessDate,
    NightAuditStatus Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    string? LastError,
    IReadOnlyList<NightAuditStepResponse> Steps);

internal sealed record NightAuditStepResponse(int Number, string Name, NightAuditStepStatus Status, string? Result, DateTimeOffset? CompletedAt);

internal sealed record GetNightAudit(Guid Id) : IQuery<Result<NightAuditResponse>>;

internal sealed class GetNightAuditHandler(FrontDeskDbContext db, ITenantContext tenant) : IQueryHandler<GetNightAudit, Result<NightAuditResponse>>
{
    public async Task<Result<NightAuditResponse>> HandleAsync(GetNightAudit request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var run = await db.NightAuditRuns.AsNoTracking().Include(candidate => candidate.Steps)
            .SingleOrDefaultAsync(candidate => candidate.Id == request.Id && candidate.PropertyId == tenant.PropertyId, cancellationToken);
        return run is null
            ? FrontDeskErrors.NightAuditNotFound
            : new NightAuditResponse(
                run.Id, run.BusinessDate, run.Status, run.StartedAt, run.CompletedAt, run.LastError,
                [.. run.Steps.OrderBy(step => step.Number).Select(step => new NightAuditStepResponse(step.Number, step.Name, step.Status, step.Result, step.CompletedAt))]);
    }
}

internal static class NightAuditEndpoints
{
    /// <summary>
    /// <c>/api/night-audits</c> (night-audit.run): <c>POST</c> starts and runs the audit of the current business date (409
    /// while one runs, 422 when the date is ahead of the calendar); <c>POST {id}/resume</c> continues a failed run (a
    /// completed run is left as it is — re-running is a no-op); <c>GET {id}</c> shows the steps.
    /// </summary>
    public static void Map(IEndpointRouteBuilder audits)
    {
        audits.MapPost(
                string.Empty,
                async (NightAuditRunner runner, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                {
                    var started = await runner.StartAsync(cancellationToken);
                    return started.IsFailure
                        ? started.Error.ToProblem()
                        : (IResult)(await dispatcher.QueryAsync(new GetNightAudit(started.Value), cancellationToken)).ToHttpResult();
                })
            .WithName("StartNightAudit")
            .Produces<NightAuditResponse>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.NightAudit.Run);

        audits.MapPost(
                "/{id:guid}/resume",
                async (Guid id, NightAuditRunner runner, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                {
                    var found = await dispatcher.QueryAsync(new GetNightAudit(id), cancellationToken);
                    if (found.IsSuccess && found.Value.Status != NightAuditStatus.Completed)
                    {
                        await runner.RunAsync(id, cancellationToken);
                        found = await dispatcher.QueryAsync(new GetNightAudit(id), cancellationToken);
                    }

                    return found.ToHttpResult();
                })
            .WithName("ResumeNightAudit")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequirePermission(Permissions.NightAudit.Run);

        audits.MapGet(
                "/{id:guid}",
                async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new GetNightAudit(id), cancellationToken)).ToHttpResult())
            .WithName("GetNightAudit")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequirePermission(Permissions.NightAudit.Run);
    }
}
