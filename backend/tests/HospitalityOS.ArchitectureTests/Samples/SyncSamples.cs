using HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Reservations.Contracts;

#pragma warning disable CA1812, CA1822, IDE0051 // Deliberate samples: never instantiated, only inspected.

namespace HospitalityOS.ArchitectureTests.Samples.EventConsumer
{
    /// <summary>Consumes another module's integration event only: asynchronous, no synchronous dependency.</summary>
    internal sealed class StayCheckedInSample
    {
        public Guid Handle(StayCheckedIn integrationEvent) => integrationEvent.StayId;
    }
}

namespace HospitalityOS.ArchitectureTests.Samples.SyncCaller
{
    /// <summary>Calls another module's contract interface: a synchronous dependency.</summary>
    internal sealed class ReservationsCallerSample
    {
        public Task<ReservationLineInfo?> CallAsync(IReservationsApi api) => api.GetLineAsync(default, Guid.Empty, CancellationToken.None);
    }
}
