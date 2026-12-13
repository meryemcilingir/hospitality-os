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
using HospitalityOS.Modules.PropertySetup.Domain.RoomTypes;
using HospitalityOS.Modules.PropertySetup.Features.Common;
using HospitalityOS.Modules.PropertySetup.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.PropertySetup.Features.RoomTypes;

internal sealed record RoomTypeResponse(
    Guid Id,
    string Code,
    string Name,
    int BaseOccupancy,
    int MaxOccupancy,
    string? Description,
    IReadOnlyList<string> Amenities,
    int ActiveRoomCount)
{
    public static RoomTypeResponse From(RoomType type, int activeRooms) =>
        new(type.Id.Value, type.Code, type.Name, type.BaseOccupancy, type.MaxOccupancy, type.Description, type.Amenities, activeRooms);
}

/// <summary>Room type fields, for create and update.</summary>
internal interface IRoomTypeFields
{
    string Code { get; }

    string Name { get; }

    int BaseOccupancy { get; }

    int MaxOccupancy { get; }

    string? Description { get; }

    IReadOnlyList<string>? Amenities { get; }
}

internal static class RoomTypeFields
{
    public static RoomTypeValues ToValues(this IRoomTypeFields fields) =>
        new(fields.Code, fields.Name, fields.BaseOccupancy, fields.MaxOccupancy, fields.Description, fields.Amenities ?? []);
}

/// <summary>Body of <c>PUT /api/room-types/{id}</c>.</summary>
internal sealed record RoomTypeBody(string Code, string Name, int BaseOccupancy, int MaxOccupancy, string? Description, IReadOnlyList<string>? Amenities)
    : IRoomTypeFields;

internal sealed class RoomTypeFieldsValidator : AbstractValidator<IRoomTypeFields>
{
    public RoomTypeFieldsValidator()
    {
        RuleFor(body => body.Code).NotEmpty().Matches("^[A-Za-z0-9]{2,10}$").WithMessage("2–10 letters or digits.");
        RuleFor(body => body.Name).Name(RoomType.NameMaxLength);
        RuleFor(body => body.BaseOccupancy).InclusiveBetween(1, RoomType.MaxGuests);
        RuleFor(body => body.MaxOccupancy).InclusiveBetween(1, RoomType.MaxGuests)
            .GreaterThanOrEqualTo(body => body.BaseOccupancy).WithMessage("Must be at least the base occupancy.");
        RuleFor(body => body.Description).MaximumLength(RoomType.DescriptionMaxLength);
        RuleFor(body => body.Amenities).TextList(RoomType.MaxAmenities, RoomType.AmenityMaxLength);
    }
}

// ---------- ListRoomTypes ----------

internal sealed record ListRoomTypes : IQuery<Result<IReadOnlyList<RoomTypeResponse>>>;

internal sealed class ListRoomTypesHandler(PropertySetupDbContext db, ITenantContext tenant)
    : IQueryHandler<ListRoomTypes, Result<IReadOnlyList<RoomTypeResponse>>>
{
    public async Task<Result<IReadOnlyList<RoomTypeResponse>>> HandleAsync(ListRoomTypes request, CancellationToken cancellationToken)
    {
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var types = await db.RoomTypes.AsNoTracking()
            .Where(type => type.PropertyId == propertyId)
            .OrderBy(type => type.Code)
            .Select(type => new { Type = type, Rooms = db.Rooms.Count(room => room.RoomTypeId == type.Id && room.IsActive) })
            .ToListAsync(cancellationToken);
        return types.Select(item => RoomTypeResponse.From(item.Type, item.Rooms)).ToList();
    }
}

// ---------- CreateRoomType ----------

internal sealed record CreateRoomType(string Code, string Name, int BaseOccupancy, int MaxOccupancy, string? Description, IReadOnlyList<string>? Amenities)
    : ICommand<Result<RoomTypeResponse>>, IRoomTypeFields;

internal sealed class CreateRoomTypeValidator : AbstractValidator<CreateRoomType>
{
    public CreateRoomTypeValidator() => Include(new RoomTypeFieldsValidator());
}

/// <summary>Publishes <c>property.room-type-changed</c>; Reservations creates the type's inventory from it (task 1.3).</summary>
internal sealed class CreateRoomTypeHandler(PropertySetupDbContext db, ITenantContext tenant, IIntegrationEventPublisher publisher, IClock clock)
    : ICommandHandler<CreateRoomType, Result<RoomTypeResponse>>
{
    public async Task<Result<RoomTypeResponse>> HandleAsync(CreateRoomType request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var code = RoomType.NormalizeCode(request.Code);
        if (await db.RoomTypes.AnyAsync(type => type.PropertyId == propertyId && type.Code == code, cancellationToken))
        {
            return PropertySetupErrors.RoomTypeCodeTaken;
        }

        var roomType = RoomType.Create(tenant.RequireTenantId(), propertyId, request.ToValues(), clock);
        db.RoomTypes.Add(roomType);
        await db.SaveChangesAsync(cancellationToken);
        await publisher.PublishRoomTypeChangedAsync(roomType, deleted: false, cancellationToken);
        return RoomTypeResponse.From(roomType, 0);
    }
}

// ---------- UpdateRoomType ----------

internal sealed record UpdateRoomType(RoomTypeId Id, string Code, string Name, int BaseOccupancy, int MaxOccupancy, string? Description, IReadOnlyList<string>? Amenities)
    : ICommand<Result<RoomTypeResponse>>, IRoomTypeFields;

internal sealed class UpdateRoomTypeValidator : AbstractValidator<UpdateRoomType>
{
    public UpdateRoomTypeValidator() => Include(new RoomTypeFieldsValidator());
}

internal sealed class UpdateRoomTypeHandler(PropertySetupDbContext db, ITenantContext tenant, IIntegrationEventPublisher publisher, IClock clock)
    : ICommandHandler<UpdateRoomType, Result<RoomTypeResponse>>
{
    public async Task<Result<RoomTypeResponse>> HandleAsync(UpdateRoomType request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var roomType = await db.RoomTypes.SingleOrDefaultAsync(type => type.Id == request.Id && type.PropertyId == propertyId, cancellationToken);
        if (roomType is null)
        {
            return PropertySetupErrors.RoomTypeNotFound;
        }

        var code = RoomType.NormalizeCode(request.Code);
        if (await db.RoomTypes.AnyAsync(type => type.PropertyId == propertyId && type.Code == code && type.Id != roomType.Id, cancellationToken))
        {
            return PropertySetupErrors.RoomTypeCodeTaken;
        }

        roomType.Update(request.ToValues(), clock);
        await db.SaveChangesAsync(cancellationToken);
        await publisher.PublishRoomTypeChangedAsync(roomType, deleted: false, cancellationToken);
        var rooms = await db.Rooms.CountAsync(room => room.RoomTypeId == roomType.Id && room.IsActive, cancellationToken);
        return RoomTypeResponse.From(roomType, rooms);
    }
}

// ---------- DeleteRoomType ----------

internal sealed record DeleteRoomType(RoomTypeId Id) : ICommand<Result>;

/// <summary>
/// Only a room type that no room (active or inactive) ever used can be deleted: its physical inventory was always
/// zero, so no reservation can depend on it. Others stay (rooms are deactivated, never deleted).
/// </summary>
internal sealed class DeleteRoomTypeHandler(PropertySetupDbContext db, ITenantContext tenant, IIntegrationEventPublisher publisher)
    : ICommandHandler<DeleteRoomType, Result>
{
    public async Task<Result> HandleAsync(DeleteRoomType request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var roomType = await db.RoomTypes.SingleOrDefaultAsync(type => type.Id == request.Id && type.PropertyId == propertyId, cancellationToken);
        if (roomType is null)
        {
            return PropertySetupErrors.RoomTypeNotFound;
        }

        if (await db.Rooms.AnyAsync(room => room.RoomTypeId == roomType.Id, cancellationToken))
        {
            return PropertySetupErrors.RoomTypeHasRooms;
        }

        db.RoomTypes.Remove(roomType);
        await db.SaveChangesAsync(cancellationToken);
        await publisher.PublishRoomTypeChangedAsync(roomType, deleted: true, cancellationToken);
        return Result.Success();
    }
}

internal static class RoomTypeEndpoints
{
    /// <summary><c>/api/room-types</c>: list, create, update, delete (property.setup.manage).</summary>
    public static void Map(IEndpointRouteBuilder roomTypes)
    {
        roomTypes.MapGet(
                string.Empty,
                async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new ListRoomTypes(), cancellationToken)).ToHttpResult())
            .WithName("ListRoomTypes")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.PropertySetup.Manage);

        roomTypes.MapPost(
                string.Empty,
                async (CreateRoomType request, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(request, cancellationToken)).ToCreated("/api/room-types", type => type.Id))
            .WithName("CreateRoomType")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequirePermission(Permissions.PropertySetup.Manage);

        roomTypes.MapPut(
                "/{id:guid}",
                async (Guid id, RoomTypeBody body, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(new UpdateRoomType(new RoomTypeId(id), body.Code, body.Name, body.BaseOccupancy, body.MaxOccupancy, body.Description, body.Amenities), cancellationToken)).ToHttpResult())
            .WithName("UpdateRoomType")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequirePermission(Permissions.PropertySetup.Manage);

        roomTypes.MapDelete(
                "/{id:guid}",
                async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(new DeleteRoomType(new RoomTypeId(id)), cancellationToken)).ToHttpResult())
            .WithName("DeleteRoomType")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequirePermission(Permissions.PropertySetup.Manage);
    }
}
