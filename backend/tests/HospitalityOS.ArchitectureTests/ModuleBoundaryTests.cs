using NetArchTest.Rules;

namespace HospitalityOS.ArchitectureTests;

/// <summary>Module boundaries (docs/01-architecture/architecture-overview.md §5). Never weaken or skip these.</summary>
public sealed class ModuleBoundaryTests
{
    private static readonly string[] _frameworkTypesForbiddenInContracts =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Npgsql",
        Solution.BuildingBlocksInfrastructureNamespace,
    ];

    [Fact]
    public void Every_module_folder_has_a_discovered_module_pair()
    {
        var modulesFolder = Path.Combine(FindBackendRoot(), "src", "Modules");
        var folders = Directory.EnumerateDirectories(modulesFolder).Select(Path.GetFileName).Order(StringComparer.Ordinal);

        // If this fails, the host does not reference the module, so none of the rules below would check it.
        Assert.Equal(folders, Solution.Modules.Select(module => module.Name).Order(StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Solution.ModuleNames), MemberType = typeof(Solution))]
    public void Module_does_not_depend_on_other_modules_internals(string name)
    {
        var module = Solution.Module(name);
        var others = Solution.Modules.Where(other => other != module);

        ArchitectureAssert.Passes(
            ModuleBoundaryRules.DoNotDependOnInternalsOf(ModuleBoundaryRules.AllTypes(module.Internals), others),
            $"{name} may reference other modules only through their *.Contracts projects.");
    }

    [Theory]
    [MemberData(nameof(Solution.ModuleNames), MemberType = typeof(Solution))]
    public void Contracts_do_not_depend_on_any_module_internals(string name)
    {
        var module = Solution.Module(name);

        ArchitectureAssert.Passes(
            ModuleBoundaryRules.DoNotDependOnInternalsOf(ModuleBoundaryRules.AllTypes(module.Contracts), Solution.Modules),
            $"{name}.Contracts is a public surface and must not expose module internals (its own included).");
    }

    [Theory]
    [MemberData(nameof(Solution.ModuleNames), MemberType = typeof(Solution))]
    public void Contracts_do_not_depend_on_persistence_web_or_infrastructure(string name)
    {
        var result = Types.InAssembly(Solution.Module(name).Contracts)
            .ShouldNot().HaveDependencyOnAny(_frameworkTypesForbiddenInContracts)
            .GetResult();

        ArchitectureAssert.Passes(result, $"{name}.Contracts holds plain DTOs, interfaces and events: no EF Core, ASP.NET Core or infrastructure types.");
    }

    [Theory]
    [MemberData(nameof(Solution.ModuleNames), MemberType = typeof(Solution))]
    public void Module_exposes_only_its_module_class(string name)
    {
        var result = Types.InAssembly(Solution.Module(name).Internals)
            .That().DoNotHaveName($"{name}Module")
            .Should().NotBePublic()
            .GetResult();

        ArchitectureAssert.Passes(result, $"Types in {name} are internal; only {name}Module is public (for the host).");
    }

    [Fact]
    public void Sync_dependency_graph_between_modules_is_acyclic()
    {
        var cycle = ModuleBoundaryRules.FindCycle(ModuleBoundaryRules.SyncDependencyGraph(Solution.Modules));

        Assert.True(cycle is null, $"Cyclic module dependency: {string.Join(" → ", cycle ?? [])}");
    }

    private static string FindBackendRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "HospitalityOS.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("HospitalityOS.slnx not found above the test output folder.");
    }
}
