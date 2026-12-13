using HospitalityOS.ArchitectureTests.Samples.Compliant;
using HospitalityOS.ArchitectureTests.Samples.Violating;
using NetArchTest.Rules;

namespace HospitalityOS.ArchitectureTests;

/// <summary>
/// Proves the rules can fail: a rule that never fails protects nothing (roadmap task 0.5 acceptance criterion).
/// </summary>
public sealed class RuleVerificationTests
{
    [Fact]
    public void Boundary_rule_fails_for_a_sample_that_references_another_modules_internals()
    {
        var types = Types.InAssembly(typeof(RuleVerificationTests).Assembly)
            .That().ResideInNamespace(typeof(ReferencesPlatformInternals).Namespace);

        var result = ModuleBoundaryRules.DoNotDependOnInternalsOf(types, Solution.Modules);

        Assert.False(result.IsSuccessful);
        Assert.Equal([typeof(ReferencesPlatformInternals).FullName], result.FailingTypeNames);
    }

    [Fact]
    public void Boundary_rule_passes_for_a_sample_that_uses_only_building_blocks()
    {
        var types = Types.InAssembly(typeof(RuleVerificationTests).Assembly)
            .That().ResideInNamespace(typeof(ReferencesOnlyBuildingBlocks).Namespace);

        Assert.True(ModuleBoundaryRules.DoNotDependOnInternalsOf(types, Solution.Modules).IsSuccessful);
    }

    [Fact]
    public void Cycle_detection_reports_the_cycle_path()
    {
        var graph = new Dictionary<string, IReadOnlySet<string>>
        {
            ["FrontDesk"] = new HashSet<string> { "Reservations", "Billing" },
            ["Reservations"] = new HashSet<string> { "PropertySetup" },
            ["PropertySetup"] = new HashSet<string> { "FrontDesk" },
            ["Billing"] = new HashSet<string>(),
        };

        Assert.Equal(["FrontDesk", "Reservations", "PropertySetup", "FrontDesk"], ModuleBoundaryRules.FindCycle(graph));
    }

    [Fact]
    public void Cycle_detection_accepts_the_documented_graph()
    {
        // Excerpt of docs/01-architecture/modules.md §3.
        var graph = new Dictionary<string, IReadOnlySet<string>>
        {
            ["Identity"] = new HashSet<string> { "Platform" },
            ["PropertySetup"] = new HashSet<string> { "Platform" },
            ["Reservations"] = new HashSet<string> { "PropertySetup" },
            ["FrontDesk"] = new HashSet<string> { "Reservations", "Billing", "Guests", "PropertySetup" },
            ["Billing"] = new HashSet<string> { "PropertySetup" },
            ["Platform"] = new HashSet<string>(),
        };

        Assert.Null(ModuleBoundaryRules.FindCycle(graph));
    }

    [Fact]
    public void Discovery_finds_the_phase_0_modules() =>
        Assert.Superset(
            new HashSet<string>(["Platform", "Identity", "PropertySetup"]),
            Solution.Modules.Select(module => module.Name).ToHashSet());

    [Fact]
    public void Calling_a_contract_interface_is_a_synchronous_dependency()
    {
        var caller = Types.InAssembly(typeof(RuleVerificationTests).Assembly).That().ResideInNamespace("HospitalityOS.ArchitectureTests.Samples.SyncCaller");

        Assert.True(ModuleBoundaryRules.DependsSynchronouslyOn(caller, Solution.Module("Reservations").Contracts));
    }

    [Fact]
    public void Consuming_an_integration_event_is_no_synchronous_dependency()
    {
        var consumer = Types.InAssembly(typeof(RuleVerificationTests).Assembly).That().ResideInNamespace("HospitalityOS.ArchitectureTests.Samples.EventConsumer");

        Assert.False(ModuleBoundaryRules.DependsSynchronouslyOn(consumer, Solution.Module("FrontDesk").Contracts));
    }
}
