using FluentValidation;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Idempotency;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Maintenance.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Maintenance.Domain;
using HospitalityOS.Modules.Maintenance.Features.Common;
using HospitalityOS.Modules.Maintenance.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Maintenance.Features.WorkOrders;

internal sealed record WorkOrderResponse(
    Guid Id,
    Guid? RoomId,
    string? RoomNumber,
    string? Location,
    WorkOrderCategory Category,
    WorkOrderPriority Priority,
    WorkOrderStatus Status,
    string Description,
    Guid? AssigneeId,
    Guid? ReportedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt);

internal static class WorkOrderViews
{
    public static async Task<IReadOnlyList<WorkOrderResponse>> DescribeAsync(IPropertySetupApi setup, PropertyId propertyId, IEnumerable<WorkOrder> orders, CancellationToken cancellationToken)
    {
        var numbers = (await setup.GetRoomsAsync(propertyId, cancellationToken)).ToDictionary(room => room.Id, room => room.Number);
        return
        [
            .. orders
                .OrderByDescending(order => order.Priority)
                .ThenBy(order => order.CreatedAt)
                .Select(order => new WorkOrderResponse(
                    order.Id, order.RoomId?.Value, order.RoomId is { } roomId ? numbers.GetValueOrDefault(roomId) : null, order.Location, order.Category, order.Priority,
                    order.Status, order.Description, order.AssigneeId?.Value, order.ReportedBy?.Value, order.CreatedAt, order.StartedAt, order.CompletedAt)),
        ];
    }

    public static async Task<WorkOrderResponse> DescribeOneAsync(IPropertySetupApi setup, WorkOrder order, CancellationToken cancellationToken) =>
        (await DescribeAsync(setup, order.PropertyId, [order], cancellationToken))[0];

    public static Task<WorkOrder?> FindAsync(MaintenanceDbContext db, ITenantContext tenant, Guid id, CancellationToken cancellationToken) =>
        db.WorkOrders.SingleOrDefaultAsync(order => order.Id == id && order.PropertyId == tenant.PropertyId, cancellationToken);

    /// <summary>The assignee, or a supervisor (<c>workorders.assign</c>) acting for them (permission matrix: TEC ◐ own, MTS ●).</summary>
    public static async Task<bool> MayExecuteAsync(WorkOrder order, ICurrentUser user, IPermissionResolver permissions, CancellationToken cancellationToken) =>
        (order.AssigneeId is { } assignee && assignee == user.UserId)
        || (await permissions.GetPermissionsAsync(cancellationToken)).Contains(Permissions.WorkOrders.Assign);

    public static async Task<Result> SaveAsync(MaintenanceDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return MaintenanceErrors.ConcurrentChange;
        }
    }
}

// ---------- CreateWorkOrder ----------

/// <summary>Anyone with <c>workorders.create</c> reports a problem in a room or at a location. Idempotent (E5).</summary>
internal sealed record CreateWorkOrder(Guid? RoomId, string? Location, WorkOrderCategory Category, WorkOrderPriority Priority, string Description)
    : ICommand<Result<WorkOrderResponse>>, IIdempotentCommand;

internal sealed class CreateWorkOrderValidator : AbstractValidator<CreateWorkOrder>
{
    public CreateWorkOrderValidator()
    {
        RuleFor(request => request.Category).IsInEnum();
        RuleFor(request => request.Priority).IsInEnum();
        RuleFor(request => request.Description).NotEmpty().MaximumLength(WorkOrder.TextMaxLength);
        RuleFor(request => request.Location).MaximumLength(WorkOrder.LocationMaxLength);
        RuleFor(request => request.Location).NotEmpty().When(request => request.RoomId is null).WithMessage("A work order needs a room or a location.");
    }
}

internal sealed class CreateWorkOrderHandler(MaintenanceDbContext db, ITenantContext tenant, IPropertySetupApi setup, IIntegrationEventPublisher publisher, ICurrentUser user, IClock clock)
    : ICommandHandler<CreateWorkOrder, Result<WorkOrderResponse>>
{
    public async Task<Result<WorkOrderResponse>> HandleAsync(CreateWorkOrder request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        RoomId? roomId = request.RoomId is { } id ? new RoomId(id) : null;
        if (roomId is { } room && !(await setup.GetRoomsAsync(propertyId, cancellationToken)).Any(candidate => candidate.Id == room))
        {
            return MaintenanceErrors.RoomNotFound;
        }

        var order = WorkOrder.Report(tenant.RequireTenantId(), propertyId, roomId, request.Location, request.Category, request.Priority, request.Description, user.UserId, clock.UtcNow);
        db.WorkOrders.Add(order);
        await db.SaveChangesAsync(cancellationToken);
        await publisher.PublishAsync(new WorkOrderCreated(order.Id, roomId?.Value, order.Category.ToString(), order.Priority.ToString(), null), cancellationToken);
        return await WorkOrderViews.DescribeOneAsync(setup, order, cancellationToken);
    }
}

// ---------- ListWorkOrders / ListMyWorkOrders ----------

/// <summary>Open work orders of the property (supervisor), or the caller's (<c>mine</c>).</summary>
internal sealed record ListWorkOrders(bool Mine) : IQuery<Result<IReadOnlyList<WorkOrderResponse>>>;

internal sealed class ListWorkOrdersHandler(MaintenanceDbContext db, ITenantContext tenant, IPropertySetupApi setup, ICurrentUser user)
    : IQueryHandler<ListWorkOrders, Result<IReadOnlyList<WorkOrderResponse>>>
{
    public async Task<Result<IReadOnlyList<WorkOrderResponse>>> HandleAsync(ListWorkOrders request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var me = user.UserId;
        var query = db.WorkOrders.AsNoTracking()
            .Where(order => order.PropertyId == propertyId && order.Status != WorkOrderStatus.Completed && order.Status != WorkOrderStatus.Cancelled);
        if (request.Mine)
        {
            query = query.Where(order => order.AssigneeId == me);
        }

        return Result.Success(await WorkOrderViews.DescribeAsync(setup, propertyId, await query.ToListAsync(cancellationToken), cancellationToken));
    }
}

// ---------- AssignWorkOrder ----------

internal sealed record AssignWorkOrder(Guid WorkOrderId, Guid AssigneeId) : ICommand<Result<WorkOrderResponse>>;

internal sealed record AssignWorkOrderBody(Guid AssigneeId);

internal sealed class AssignWorkOrderValidator : AbstractValidator<AssignWorkOrder>
{
    public AssignWorkOrderValidator() => RuleFor(request => request.AssigneeId).NotEmpty();
}

internal sealed class AssignWorkOrderHandler(MaintenanceDbContext db, ITenantContext tenant, IPropertySetupApi setup)
    : ICommandHandler<AssignWorkOrder, Result<WorkOrderResponse>>
{
    public async Task<Result<WorkOrderResponse>> HandleAsync(AssignWorkOrder request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var order = await WorkOrderViews.FindAsync(db, tenant, request.WorkOrderId, cancellationToken);
        if (order is null)
        {
            return MaintenanceErrors.WorkOrderNotFound;
        }

        if (!order.CanBeAssigned)
        {
            return MaintenanceErrors.WorkOrderNotAssignable;
        }

        order.AssignTo(new UserId(request.AssigneeId));
        var saved = await WorkOrderViews.SaveAsync(db, cancellationToken);
        return saved.IsFailure ? saved.Error : await WorkOrderViews.DescribeOneAsync(setup, order, cancellationToken);
    }
}

// ---------- StartWorkOrder / CompleteWorkOrder ----------

internal sealed record StartWorkOrder(Guid WorkOrderId) : ICommand<Result<WorkOrderResponse>>;

internal sealed class StartWorkOrderHandler(MaintenanceDbContext db, ITenantContext tenant, IPropertySetupApi setup, ICurrentUser user, IPermissionResolver permissions, IClock clock)
    : ICommandHandler<StartWorkOrder, Result<WorkOrderResponse>>
{
    public async Task<Result<WorkOrderResponse>> HandleAsync(StartWorkOrder request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var order = await WorkOrderViews.FindAsync(db, tenant, request.WorkOrderId, cancellationToken);
        if (order is null)
        {
            return MaintenanceErrors.WorkOrderNotFound;
        }

        if (!await WorkOrderViews.MayExecuteAsync(order, user, permissions, cancellationToken))
        {
            return MaintenanceErrors.NotYourWorkOrder;
        }

        if (order.Status != WorkOrderStatus.Assigned)
        {
            return MaintenanceErrors.InvalidWorkOrderTransition;
        }

        order.Start(clock.UtcNow);
        var saved = await WorkOrderViews.SaveAsync(db, cancellationToken);
        return saved.IsFailure ? saved.Error : await WorkOrderViews.DescribeOneAsync(setup, order, cancellationToken);
    }
}

/// <summary>Completes the work order. The room stays out of order/service until a supervisor returns it (owner, 2026-12-13).</summary>
internal sealed record CompleteWorkOrder(Guid WorkOrderId) : ICommand<Result<WorkOrderResponse>>;

internal sealed class CompleteWorkOrderHandler(
    MaintenanceDbContext db,
    ITenantContext tenant,
    IPropertySetupApi setup,
    IIntegrationEventPublisher publisher,
    ICurrentUser user,
    IPermissionResolver permissions,
    IClock clock)
    : ICommandHandler<CompleteWorkOrder, Result<WorkOrderResponse>>
{
    public async Task<Result<WorkOrderResponse>> HandleAsync(CompleteWorkOrder request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var order = await WorkOrderViews.FindAsync(db, tenant, request.WorkOrderId, cancellationToken);
        if (order is null)
        {
            return MaintenanceErrors.WorkOrderNotFound;
        }

        if (!await WorkOrderViews.MayExecuteAsync(order, user, permissions, cancellationToken))
        {
            return MaintenanceErrors.NotYourWorkOrder;
        }

        if (order.Status is not (WorkOrderStatus.Assigned or WorkOrderStatus.InProgress))
        {
            return MaintenanceErrors.InvalidWorkOrderTransition;
        }

        order.Complete(clock.UtcNow);
        var saved = await WorkOrderViews.SaveAsync(db, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        await publisher.PublishAsync(new WorkOrderCompleted(order.Id, order.RoomId?.Value, order.SourceRequestId), cancellationToken);
        return await WorkOrderViews.DescribeOneAsync(setup, order, cancellationToken);
    }
}

internal static class WorkOrderEndpoints
{
    /// <summary>
    /// <c>/api/work-orders</c>: report (workorders.create), all open (workorders.assign), mine and start/complete
    /// (workorders.execute), assignee (workorders.assign).
    /// </summary>
    public static void Map(IEndpointRouteBuilder orders)
    {
        orders.MapPost(
                string.Empty,
                async (CreateWorkOrder request, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(request, cancellationToken)).ToHttpResult(value => TypedResults.Created($"/api/work-orders/{value.Id}", value)))
            .WithName("CreateWorkOrder")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequirePermission(Permissions.WorkOrders.Create);

        orders.MapGet(
                string.Empty,
                async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new ListWorkOrders(Mine: false), cancellationToken)).ToHttpResult())
            .WithName("ListWorkOrders")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.WorkOrders.Assign);

        orders.MapGet(
                "/mine",
                async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new ListWorkOrders(Mine: true), cancellationToken)).ToHttpResult())
            .WithName("ListMyWorkOrders")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.WorkOrders.Execute);

        orders.MapPut(
                "/{id:guid}/assignee",
                async (Guid id, AssignWorkOrderBody body, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(new AssignWorkOrder(id, body.AssigneeId), cancellationToken)).ToHttpResult())
            .WithName("AssignWorkOrder")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.WorkOrders.Assign);

        orders.MapPost(
                "/{id:guid}/start",
                async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(new StartWorkOrder(id), cancellationToken)).ToHttpResult())
            .WithName("StartWorkOrder")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.WorkOrders.Execute);

        orders.MapPost(
                "/{id:guid}/completion",
                async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(new CompleteWorkOrder(id), cancellationToken)).ToHttpResult())
            .WithName("CompleteWorkOrder")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.WorkOrders.Execute);
    }
}
