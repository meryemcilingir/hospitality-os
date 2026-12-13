using FluentValidation;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.PropertySetup.Domain.Floors;
using HospitalityOS.Modules.PropertySetup.Features.Common;
using HospitalityOS.Modules.PropertySetup.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.PropertySetup.Features.Floors;

internal sealed record FloorResponse(Guid Id, int Number, string Name, int RoomCount)
{
    public static FloorResponse From(Floor floor, int roomCount) => new(floor.Id.Value, floor.Number, floor.Name, roomCount);
}

/// <summary>Floor number and name, for create and update.</summary>
internal interface IFloorFields
{
    int Number { get; }

    string Name { get; }
}

/// <summary>Body of <c>PUT /api/floors/{id}</c>.</summary>
internal sealed record FloorBody(int Number, string Name) : IFloorFields;

internal sealed class FloorFieldsValidator : AbstractValidator<IFloorFields>
{
    public FloorFieldsValidator()
    {
        RuleFor(body => body.Number).InclusiveBetween(Floor.MinNumber, Floor.MaxNumber);
        RuleFor(body => body.Name).Name(Floor.NameMaxLength);
    }
}

// ---------- ListFloors ----------

internal sealed record ListFloors : IQuery<Result<IReadOnlyList<FloorResponse>>>;

internal sealed class ListFloorsHandler(PropertySetupDbContext db, ITenantContext tenant) : IQueryHandler<ListFloors, Result<IReadOnlyList<FloorResponse>>>
{
    public async Task<Result<IReadOnlyList<FloorResponse>>> HandleAsync(ListFloors request, CancellationToken cancellationToken)
    {
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var floors = await db.Floors.AsNoTracking()
            .Where(floor => floor.PropertyId == propertyId)
            .OrderBy(floor => floor.Number)
            .Select(floor => new { Floor = floor, Rooms = db.Rooms.Count(room => room.FloorId == floor.Id && room.IsActive) })
            .ToListAsync(cancellationToken);
        return floors.Select(item => FloorResponse.From(item.Floor, item.Rooms)).ToList();
    }
}

// ---------- CreateFloor ----------

internal sealed record CreateFloor(int Number, string Name) : ICommand<Result<FloorResponse>>, IFloorFields;

internal sealed class CreateFloorValidator : AbstractValidator<CreateFloor>
{
    public CreateFloorValidator() => Include(new FloorFieldsValidator());
}

internal sealed class CreateFloorHandler(PropertySetupDbContext db, ITenantContext tenant, IClock clock) : ICommandHandler<CreateFloor, Result<FloorResponse>>
{
    public async Task<Result<FloorResponse>> HandleAsync(CreateFloor request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        if (await db.Floors.AnyAsync(floor => floor.PropertyId == propertyId && floor.Number == request.Number, cancellationToken))
        {
            return PropertySetupErrors.FloorNumberTaken;
        }

        var floor = Floor.Create(tenant.RequireTenantId(), propertyId, request.Number, request.Name, clock);
        db.Floors.Add(floor);
        await db.SaveChangesAsync(cancellationToken);
        return FloorResponse.From(floor, 0);
    }
}

// ---------- UpdateFloor ----------

internal sealed record UpdateFloor(FloorId Id, int Number, string Name) : ICommand<Result<FloorResponse>>, IFloorFields;

internal sealed class UpdateFloorValidator : AbstractValidator<UpdateFloor>
{
    public UpdateFloorValidator() => Include(new FloorFieldsValidator());
}

/// <summary>Renumbering a floor publishes <c>property.room-changed</c> for each of its rooms (the event carries the floor).</summary>
internal sealed class UpdateFloorHandler(PropertySetupDbContext db, ITenantContext tenant, IIntegrationEventPublisher publisher, IClock clock)
    : ICommandHandler<UpdateFloor, Result<FloorResponse>>
{
    public async Task<Result<FloorResponse>> HandleAsync(UpdateFloor request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var floor = await db.Floors.SingleOrDefaultAsync(candidate => candidate.Id == request.Id && candidate.PropertyId == propertyId, cancellationToken);
        if (floor is null)
        {
            return PropertySetupErrors.FloorNotFound;
        }

        if (await db.Floors.AnyAsync(other => other.PropertyId == propertyId && other.Number == request.Number && other.Id != floor.Id, cancellationToken))
        {
            return PropertySetupErrors.FloorNumberTaken;
        }

        var renumbered = floor.Update(request.Number, request.Name, clock);
        await db.SaveChangesAsync(cancellationToken);

        var rooms = await db.Rooms.Where(room => room.FloorId == floor.Id).OrderBy(room => room.Number).ToListAsync(cancellationToken);
        if (renumbered)
        {
            foreach (var room in rooms)
            {
                await publisher.PublishRoomChangedAsync(room, floor, previousRoomType: null, cancellationToken);
            }
        }

        return FloorResponse.From(floor, rooms.Count(room => room.IsActive));
    }
}

// ---------- DeleteFloor ----------

internal sealed record DeleteFloor(FloorId Id) : ICommand<Result>;

internal sealed class DeleteFloorHandler(PropertySetupDbContext db, ITenantContext tenant) : ICommandHandler<DeleteFloor, Result>
{
    public async Task<Result> HandleAsync(DeleteFloor request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var floor = await db.Floors.SingleOrDefaultAsync(candidate => candidate.Id == request.Id && candidate.PropertyId == propertyId, cancellationToken);
        if (floor is null)
        {
            return PropertySetupErrors.FloorNotFound;
        }

        // Inactive rooms still reference the floor (rooms are never deleted).
        if (await db.Rooms.AnyAsync(room => room.FloorId == floor.Id, cancellationToken))
        {
            return PropertySetupErrors.FloorHasRooms;
        }

        db.Floors.Remove(floor);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

internal static class FloorEndpoints
{
    /// <summary><c>/api/floors</c>: list, create, update, delete (property.setup.manage).</summary>
    public static void Map(IEndpointRouteBuilder floors)
    {
        floors.MapGet(
                string.Empty,
                async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new ListFloors(), cancellationToken)).ToHttpResult())
            .WithName("ListFloors")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.PropertySetup.Manage);

        floors.MapPost(
                string.Empty,
                async (CreateFloor request, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(request, cancellationToken)).ToCreated("/api/floors", floor => floor.Id))
            .WithName("CreateFloor")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequirePermission(Permissions.PropertySetup.Manage);

        floors.MapPut(
                "/{id:guid}",
                async (Guid id, FloorBody body, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(new UpdateFloor(new FloorId(id), body.Number, body.Name), cancellationToken)).ToHttpResult())
            .WithName("UpdateFloor")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequirePermission(Permissions.PropertySetup.Manage);

        floors.MapDelete(
                "/{id:guid}",
                async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(new DeleteFloor(new FloorId(id)), cancellationToken)).ToHttpResult())
            .WithName("DeleteFloor")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequirePermission(Permissions.PropertySetup.Manage);
    }
}
