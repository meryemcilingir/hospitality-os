using NetArchTest.Rules;

namespace HospitalityOS.ArchitectureTests;

/// <summary>Layering rules (docs/01-architecture/architecture-overview.md §5).</summary>
public sealed class LayeringTests
{
    private static readonly string[] _persistenceAndWeb =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Npgsql",
        Solution.BuildingBlocksInfrastructureNamespace,
    ];

    [Fact]
    public void Nothing_depends_on_the_host()
    {
        var assemblies = Solution.Modules
            .SelectMany(module => new[] { module.Internals, module.Contracts })
            .Append(Solution.BuildingBlocks)
            .Append(Solution.BuildingBlocksInfrastructure);

        var result = Types.InAssemblies(assemblies)
            .ShouldNot().HaveDependencyOnAny(Solution.TypeNames([Solution.Host]))
            .GetResult();

        ArchitectureAssert.Passes(result, "The host is the composition root; modules and building blocks never reference it.");
    }

    [Fact]
    public void Building_blocks_do_not_depend_on_modules()
    {
        var result = Types.InAssemblies([Solution.BuildingBlocks, Solution.BuildingBlocksInfrastructure])
            .ShouldNot().HaveDependencyOnAny(Solution.TypeNames(Solution.Modules.SelectMany(module => new[] { module.Internals, module.Contracts })))
            .GetResult();

        ArchitectureAssert.Passes(result, "Building blocks are shared by all modules and know none of them.");
    }

    [Fact]
    public void Building_block_abstractions_do_not_depend_on_persistence_or_web()
    {
        var result = Types.InAssembly(Solution.BuildingBlocks).ShouldNot().HaveDependencyOnAny(_persistenceAndWeb).GetResult();

        ArchitectureAssert.Passes(result, "HospitalityOS.BuildingBlocks holds abstractions only; EF Core and HTTP live in BuildingBlocks.Infrastructure.");
    }

    [Fact]
    public void Only_the_platform_module_uses_the_platform_role()
    {
        var others = Solution.Modules.Where(module => module.Name != "Platform").SelectMany(module => new[] { module.Internals, module.Contracts });

        var result = Types.InAssemblies(others)
            .ShouldNot().HaveDependencyOn("HospitalityOS.BuildingBlocks.Infrastructure.Messaging.PlatformDataSource")
            .GetResult();

        ArchitectureAssert.Passes(result, "hos_platform (BYPASSRLS) is platform infrastructure: besides the building blocks only the Platform module's demo registry uses it (ADR-0018).");
    }

    [Theory]
    [MemberData(nameof(Solution.ModuleNames), MemberType = typeof(Solution))]
    public void Domain_does_not_depend_on_persistence_or_web(string name)
    {
        var module = Solution.Module(name);

        var result = Types.InAssembly(module.Internals)
            .That().ResideInNamespace($"{module.Namespace}.Domain")
            .ShouldNot().HaveDependencyOnAny(_persistenceAndWeb)
            .GetResult();

        ArchitectureAssert.Passes(result, $"{name}.Domain is plain C#: no EF Core, ASP.NET Core or infrastructure types.");
    }
}
