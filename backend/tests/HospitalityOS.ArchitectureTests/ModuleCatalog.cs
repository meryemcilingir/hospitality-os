using System.Reflection;

namespace HospitalityOS.ArchitectureTests;

/// <summary>A module's two assemblies: internals (<c>HospitalityOS.Modules.X</c>) and public surface (<c>….Contracts</c>).</summary>
internal sealed record ModuleAssemblies(string Name, Assembly Internals, Assembly Contracts)
{
    public string Namespace => $"{Solution.ModulesNamespace}.{Name}";

    public override string ToString() => Name;
}

/// <summary>Assemblies under test, discovered by naming convention from the test output folder.</summary>
internal static class Solution
{
    public const string RootNamespace = "HospitalityOS";
    public const string ModulesNamespace = "HospitalityOS.Modules";
    public const string HostNamespace = "HospitalityOS.Api";
    public const string BuildingBlocksInfrastructureNamespace = "HospitalityOS.BuildingBlocks.Infrastructure";
    private const string ContractsSuffix = ".Contracts";

    public static readonly Assembly BuildingBlocks = Load("HospitalityOS.BuildingBlocks");
    public static readonly Assembly BuildingBlocksInfrastructure = Load(BuildingBlocksInfrastructureNamespace);
    public static readonly Assembly Host = Load(HostNamespace);

    public static readonly IReadOnlyList<ModuleAssemblies> Modules = DiscoverModules();

    /// <summary>Module names as xUnit theory data (strings, so test cases are listed per module).</summary>
    public static TheoryData<string> ModuleNames => [.. Modules.Select(module => module.Name)];

    public static ModuleAssemblies Module(string name) => Modules.Single(module => module.Name == name);

    /// <summary>Top-level type names of a module's internals: what no other module may depend on.</summary>
    public static string[] InternalTypeNames(IEnumerable<ModuleAssemblies> modules) =>
        TypeNames(modules.Select(module => module.Internals));

    /// <summary>
    /// Full names of the top-level types declared in <paramref name="assemblies"/>. Rules match these exact names rather
    /// than namespace prefixes: NetArchTest also matches string literals, so a prefix such as
    /// <c>HospitalityOS.Modules</c> would flag code that merely contains that text.
    /// </summary>
    public static string[] TypeNames(IEnumerable<Assembly> assemblies) =>
        [.. assemblies.SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.Namespace is not null && !type.IsNested && !type.Name.StartsWith('<'))
            .Select(type => type.FullName!)];

    private static Assembly Load(string name) => Assembly.Load(new AssemblyName(name));

    private static List<ModuleAssemblies> DiscoverModules()
    {
        var names = Directory.EnumerateFiles(AppContext.BaseDirectory, $"{ModulesNamespace}.*.dll")
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

        var modules = new List<ModuleAssemblies>();
        foreach (var internals in names.Where(name => !name.EndsWith(ContractsSuffix, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            var contracts = internals + ContractsSuffix;
            if (!names.Contains(contracts))
            {
                throw new InvalidOperationException($"Module '{internals}' has no '{contracts}' project.");
            }

            modules.Add(new ModuleAssemblies(internals[(ModulesNamespace.Length + 1)..], Load(internals), Load(contracts)));
        }

        var orphanContracts = names.Where(name => name.EndsWith(ContractsSuffix, StringComparison.Ordinal)
            && !names.Contains(name[..^ContractsSuffix.Length]));
        if (orphanContracts.Any())
        {
            throw new InvalidOperationException($"Contracts without a module: {string.Join(", ", orphanContracts)}.");
        }

        return modules;
    }
}
