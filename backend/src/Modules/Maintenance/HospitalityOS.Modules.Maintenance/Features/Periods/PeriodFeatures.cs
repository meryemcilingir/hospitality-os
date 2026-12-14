using FluentValidation;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Idempotency;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Realtime;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Maintenance.Contracts;
using HospitalityOS.Modules.Maintenance.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Maintenance.Domain;
using HospitalityOS.Modules.Maintenance.Features.Common;
using HospitalityOS.Modules.Maintenance.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HospitalityOS.Modules.Maintenance.Features.Periods;

/// <summary>
/// An out-of-order/out-of-service period. <c>WorkOrderCompleted</c> (task 2.7): the linked work order is done but the
/// room is still blocked — return it to service? <c>Prolonged</c>: open-ended out of service for at least the property's
/// <c>oosWarningDays</c>; <c>Days</c>: nights since the start on the business date.
/// </summary>
internal sealed record OperationalPeriodResponse(
    Guid Id,
    Guid RoomId,
    string? RoomNumber,
    RoomOperationalState State,
    DateOnly From,
    DateOnly? To,
    string Reason,
    Guid? WorkOrderId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReturnedAt,
    bool WorkOrderCompleted,
    bool Prolonged,
    int Days);

internal static class PeriodViews
{
    public static async Task<IReadOnlyList<OperationalPeriodResponse>> DescribeAsync(
        MaintenanceDbContext db,
        IPropertySetupApi setup,
        MaintenanceDates dates,
        PropertyId propertyId,
        IReadOnlyCollection<OperationalPeriod> periods,
        CancellationToken cancellationToken)
    {
        var numbers = (await setup.GetRoomsAsync(propertyId, cancellationToken)).ToDictionary(room => room.Id, room => room.Number);
        var threshold = (await setup.GetSettingsAsync(propertyId, cancellationToken))?.OosWarningDays ?? 7;
        var today = await dates.TodayAsync(propertyId, cancellationToken) ?? DateOnly.MinValue;
        var orderIds = periods.Where(period => period.WorkOrderId is not null).Select(period => period.WorkOrderId!.Value).ToList();
        var completed = (await db.WorkOrders.AsNoTracking()
                .Where(order => orderIds.Contains(order.Id) && order.Status == WorkOrderStatus.Completed)
                .Select(order => order.Id)
                .ToListAsync(cancellationToken))
            .ToHashSet();
        return
        [
            .. periods
                .OrderBy(period => period.From)
                .Select(period => new OperationalPeriodResponse(
                    period.Id, period.RoomId.Value, numbers.GetValueOrDefault(period.RoomId), period.State, period.From, period.To, period.Reason, period.WorkOrderId,
                    period.CreatedAt, period.ReturnedAt,
                    !period.IsReturned && period.WorkOrderId is { } orderId && completed.Contains(orderId),
                    period.State == RoomOperationalState.OutOfService && period.To is null && !period.IsReturned && today.DayNumber - period.From.DayNumber >= threshold,
                    Math.Max(0, today.DayNumber - period.From.DayNumber))),
        ];
    }

    public static Task HintAsync(IRealtimeNotifier notifier, OperationalPeriod period, CancellationToken cancellationToken) =>
        notifier.NotifyDepartmentAsync(Department.Maintenance, new RealtimeMessage(MaintenanceMessageTypes.WorkOrdersChanged, new { periodId = period.Id }), cancellationToken);
}

// ---------- ListOperationalPeriods ----------

/// <summary>Current and future out-of-order / out-of-service periods of the selected property.</summary>
internal sealed record ListOperationalPeriods : IQuery<Result<IReadOnlyList<OperationalPeriodResponse>>>;

internal sealed class ListOperationalPeriodsHandler(MaintenanceDbContext db, ITenantContext tenant, IPropertySetupApi setup, MaintenanceDates dates)
    : IQueryHandler<ListOperationalPeriods, Result<IReadOnlyList<OperationalPeriodResponse>>>
{
    public async Task<Result<IReadOnlyList<OperationalPeriodResponse>>> HandleAsync(ListOperationalPeriods request, CancellationToken cancellationToken)
    {
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var today = await dates.TodayAsync(propertyId, cancellationToken) ?? DateOnly.MinValue;
        var periods = await db.Periods.AsNoTracking()
            .Where(period => period.PropertyId == propertyId && (period.To == null || period.To > today) && (period.To == null || period.To > period.From))
            .ToListAsync(cancellationToken);
        return Result.Success(await PeriodViews.DescribeAsync(db, setup, dates, propertyId, periods, cancellationToken));
    }
}

// ---------- StartOperationalPeriod ----------

/// <summary>
/// Sets a room out of order (M1: inventory drops for <c>[from, to)</c>; Reservations raises conflicts, M2) or out of service
/// (M3: no inventory change, no new assignments or check-ins). OOO needs <c>to</c> (≤ 730 nights); OOS may stay open
/// (owner, 2026-12-13). Starts on or after the business date; never overlaps another period of the room. Idempotent (E5).
/// </summary>
internal sealed record StartOperationalPeriod(Guid RoomId, RoomOperationalState State, DateOnly From, DateOnly? To, string Reason, Guid? WorkOrderId)
    : ICommand<Result<OperationalPeriodResponse>>, IIdempotentCommand;

internal sealed class StartOperationalPeriodValidator : AbstractValidator<StartOperationalPeriod>
{
    public StartOperationalPeriodValidator()
    {
        RuleFor(request => request.RoomId).NotEmpty();
        RuleFor(request => request.State).IsInEnum().NotEqual(RoomOperationalState.InService);
        RuleFor(request => request.Reason).NotEmpty().MaximumLength(OperationalPeriod.ReasonMaxLength);
        RuleFor(request => request.To).NotNull().When(request => request.State == RoomOperationalState.OutOfOrder)
            .WithMessage("An out-of-order period needs an end date (it reduces inventory, M1).");
        RuleFor(request => request.To).GreaterThan(request => request.From).When(request => request.To is not null);
        RuleFor(request => request.To)
            .Must((request, to) => to!.Value.DayNumber - request.From.DayNumber <= OperationalPeriod.MaxNights)
            .When(request => request.To is not null)
            .WithMessage($"A period is at most {OperationalPeriod.MaxNights} nights.");
    }
}

internal sealed class StartOperationalPeriodHandler(
    MaintenanceDbContext db,
    ITenantContext tenant,
    IPropertySetupApi setup,
    MaintenanceDates dates,
    IIntegrationEventPublisher publisher,
    IRealtimeNotifier notifier,
    ICurrentUser user,
    IClock clock)
    : ICommandHandler<StartOperationalPeriod, Result<OperationalPeriodResponse>>
{
    public async Task<Result<OperationalPeriodResponse>> HandleAsync(StartOperationalPeriod request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var roomId = new RoomId(request.RoomId);
        if (!(await setup.GetRoomsAsync(propertyId, cancellationToken)).Any(room => room.Id == roomId && room.IsActive))
        {
            return MaintenanceErrors.RoomNotFound;
        }

        if (await dates.TodayAsync(propertyId, cancellationToken) is not { } today)
        {
            return MaintenanceErrors.PropertyNotConfigured;
        }

        if (request.From < today)
        {
            return MaintenanceErrors.PeriodInPast;
        }

        if (request.WorkOrderId is { } workOrderId && !await db.WorkOrders.AnyAsync(order => order.Id == workOrderId && order.PropertyId == propertyId, cancellationToken))
        {
            return MaintenanceErrors.WorkOrderNotFound;
        }

        if (await db.Periods.AnyAsync(
                period => period.RoomId == roomId && period.From < (request.To ?? DateOnly.MaxValue) && request.From < (period.To ?? DateOnly.MaxValue) && (period.To == null || period.From < period.To),
                cancellationToken))
        {
            return MaintenanceErrors.PeriodOverlaps;
        }

        var period = OperationalPeriod.Start(tenant.RequireTenantId(), propertyId, roomId, request.State, request.From, request.To, request.Reason, request.WorkOrderId, user.UserId, clock.UtcNow);
        db.Periods.Add(period);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (PostgresErrors.Is(exception, PostgresErrorCodes.ExclusionViolation, PostgresErrorCodes.DeadlockDetected))
        {
            return MaintenanceErrors.PeriodOverlaps; // a concurrent period for the room won (EXCLUDE constraint)
        }

        await publisher.PublishAsync(
            new RoomOperationalStatusChanged(period.Id, roomId.Value, period.State.ToString(), period.From, period.To, period.Reason, period.WorkOrderId),
            cancellationToken);
        await PeriodViews.HintAsync(notifier, period, cancellationToken);
        return (await PeriodViews.DescribeAsync(db, setup, dates, propertyId, [period], cancellationToken))[0];
    }
}

// ---------- ReturnToService ----------

/// <summary>M5: the room is back in service from the business date; Reservations gives back the remaining OOO nights.</summary>
internal sealed record ReturnToService(Guid PeriodId) : ICommand<Result<OperationalPeriodResponse>>;

internal sealed class ReturnToServiceHandler(
    MaintenanceDbContext db,
    ITenantContext tenant,
    IPropertySetupApi setup,
    MaintenanceDates dates,
    IIntegrationEventPublisher publisher,
    IRealtimeNotifier notifier,
    ICurrentUser user,
    IClock clock)
    : ICommandHandler<ReturnToService, Result<OperationalPeriodResponse>>
{
    public async Task<Result<OperationalPeriodResponse>> HandleAsync(ReturnToService request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var period = await db.Periods.SingleOrDefaultAsync(candidate => candidate.Id == request.PeriodId && candidate.PropertyId == tenant.PropertyId, cancellationToken);
        if (period is null)
        {
            return MaintenanceErrors.PeriodNotFound;
        }

        if (period.IsReturned)
        {
            return MaintenanceErrors.AlreadyReturned;
        }

        if (await dates.TodayAsync(period.PropertyId, cancellationToken) is not { } today)
        {
            return MaintenanceErrors.PropertyNotConfigured;
        }

        var formerEnd = period.ReturnToService(today, user.UserId, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        await publisher.PublishAsync(
            new RoomOperationalStatusChanged(period.Id, period.RoomId.Value, nameof(RoomOperationalState.InService), period.To!.Value, formerEnd, period.Reason, period.WorkOrderId),
            cancellationToken);
        await PeriodViews.HintAsync(notifier, period, cancellationToken);
        return (await PeriodViews.DescribeAsync(db, setup, dates, period.PropertyId, [period], cancellationToken))[0];
    }
}

internal static class OperationalPeriodEndpoints
{
    /// <summary><c>/api/maintenance/periods</c>: list, start (OOO/OOS), return to service — all <c>rooms.set-ooo</c>.</summary>
    public static void Map(IEndpointRouteBuilder periods)
    {
        periods.MapGet(
                string.Empty,
                async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new ListOperationalPeriods(), cancellationToken)).ToHttpResult())
            .WithName("ListOperationalPeriods")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.Rooms.SetOutOfOrder);

        periods.MapPost(
                string.Empty,
                async (StartOperationalPeriod request, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(request, cancellationToken)).ToHttpResult(value => TypedResults.Created($"/api/maintenance/periods/{value.Id}", value)))
            .WithName("StartOperationalPeriod")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Rooms.SetOutOfOrder);

        periods.MapPost(
                "/{id:guid}/return-to-service",
                async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(new ReturnToService(id), cancellationToken)).ToHttpResult())
            .WithName("ReturnRoomToService")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Rooms.SetOutOfOrder);
    }
}
