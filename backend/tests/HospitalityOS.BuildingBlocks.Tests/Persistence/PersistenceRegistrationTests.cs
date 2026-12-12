using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.BuildingBlocks.Tests.Persistence;

public sealed class PersistenceRegistrationTests
{
    private static IConfiguration Configuration(string? connectionString) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [$"ConnectionStrings:{ConnectionStringNames.Database}"] = connectionString })
            .Build();

    [Fact]
    public void Missing_application_connection_string_fails_at_startup()
    {
        var services = new ServiceCollection().AddDispatcher();

        Assert.Throws<InvalidOperationException>(() => services.AddPersistence(Configuration(null)));
    }

    [Fact]
    public void Persistence_must_be_registered_after_the_dispatcher()
    {
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddPersistence(Configuration("Host=localhost")));
    }

    [Fact]
    public void Pipeline_is_logging_validation_transaction_idempotency()
    {
        var services = new ServiceCollection().AddDispatcher().AddPersistence(Configuration("Host=localhost"));

        var behaviours = services
            .Where(descriptor => descriptor.ServiceType == typeof(IPipelineBehavior<,>))
            .Select(descriptor => descriptor.ImplementationType!.Name)
            .ToList();

        Assert.Equal(
            // Idempotency inside the transaction: its stored result commits with the command (task 0.9).
            ["LoggingBehavior`2", "ValidationBehavior`2", "CommandTransactionBehavior`2", "QueryTransactionBehavior`2", "IdempotencyBehavior`2"],
            behaviours);
    }
}
