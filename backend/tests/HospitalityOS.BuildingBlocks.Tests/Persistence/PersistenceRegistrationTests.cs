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
    public void Transaction_behaviours_are_the_innermost_pipeline_steps()
    {
        var services = new ServiceCollection().AddDispatcher().AddPersistence(Configuration("Host=localhost"));

        var behaviours = services
            .Where(descriptor => descriptor.ServiceType == typeof(IPipelineBehavior<,>))
            .Select(descriptor => descriptor.ImplementationType!.Name)
            .ToList();

        Assert.Equal(
            ["LoggingBehavior`2", "ValidationBehavior`2", "CommandTransactionBehavior`2", "QueryTransactionBehavior`2"],
            behaviours);
    }
}
