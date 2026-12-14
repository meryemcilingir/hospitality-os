using HospitalityOS.IntegrationTests;

namespace HospitalityOS.Simulation.Tests;

/// <summary>
/// The run's database with a shared API that does not handle events: only the virtual-clock host of the test does, as
/// in the compose stack, where the API waits until the seed process has finished. Two processors would deliver a room's
/// quick succession of changes (Dirty → Cleaning → Clean) out of order to the board.
/// </summary>
public sealed class SimulationDatabase() : PostgresFixture(new Dictionary<string, string> { ["Messaging:Outbox:Enabled"] = "false" });
