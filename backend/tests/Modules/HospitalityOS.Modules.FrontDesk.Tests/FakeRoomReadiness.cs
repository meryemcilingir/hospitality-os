using System.Collections.Concurrent;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.IntegrationTests;
using HospitalityOS.Modules.FrontDesk.Features.Common;
using HospitalityOS.Modules.PropertySetup.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.Modules.FrontDesk.Tests;

/// <summary>
/// Stands in for Maintenance (operational) and Housekeeping (cleanliness) until phase 2 connects them (tasks 2.1, 2.3):
/// rooms answer what a test set, everything else is in service with unknown cleanliness.
/// </summary>
internal sealed class FakeRoomReadiness : IRoomReadiness
{
    private static readonly ConcurrentDictionary<Guid, RoomReadinessInfo> _rooms = new();

    public static void Set(Guid roomId, OperationalState operational, CleanlinessState cleanliness) =>
        _rooms[roomId] = new RoomReadinessInfo(operational, cleanliness);

    public Task<RoomReadinessInfo> GetAsync(PropertyId propertyId, RoomId roomId, DateOnly businessDate, CancellationToken cancellationToken) =>
        Task.FromResult(_rooms.TryGetValue(roomId.Value, out var info) ? info : new RoomReadinessInfo(OperationalState.InService, CleanlinessState.Unknown));
}

/// <summary>A second API on the run's database whose room readiness port is <see cref="FakeRoomReadiness"/>.</summary>
public sealed class FakeReadinessApi(PostgresFixture database) : IAsyncLifetime
{
    public ApiFactory Api { get; } = new(database, configureServices: services => services.AddScoped<IRoomReadiness, FakeRoomReadiness>());

    public async ValueTask InitializeAsync() => await Api.StartAsync();

    public async ValueTask DisposeAsync() => await Api.DisposeAsync();
}
