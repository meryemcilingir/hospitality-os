using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.Reservations.Features.Inventory;

/// <summary>
/// The daily job (task 1.3): extends the property's inventory to <c>today + 729</c> and re-syncs the physical counts.
/// Dispatched by the scheduled property job for every property that has inventory, in that property's tenant context;
/// no endpoint. A property without settings is left alone.
/// </summary>
internal sealed record ExtendInventoryHorizon : ICommand<Result>;

internal sealed class ExtendInventoryHorizonHandler(InventorySync sync, ITenantContext tenant) : ICommandHandler<ExtendInventoryHorizon, Result>
{
    public async Task<Result> HandleAsync(ExtendInventoryHorizon request, CancellationToken cancellationToken)
    {
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        await sync.SyncAsync(propertyId, cancellationToken);
        return Result.Success();
    }
}
