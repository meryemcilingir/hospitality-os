using NetArchTest.Rules;
using TestResult = NetArchTest.Rules.TestResult;

namespace HospitalityOS.ArchitectureTests;

/// <summary>
/// The boundary rules as reusable functions, so the same rule runs against the real modules and against the
/// deliberately violating samples (namespace <c>HospitalityOS.ArchitectureTests.Samples</c>).
/// </summary>
internal static class ModuleBoundaryRules
{
    /// <summary>Every type of an assembly as a filterable selection (all our types live under <c>HospitalityOS</c>).</summary>
    public static PredicateList AllTypes(System.Reflection.Assembly assembly) =>
        Types.InAssembly(assembly).That().ResideInNamespace(Solution.RootNamespace);

    /// <summary>
    /// A module may use another module only through its Contracts (CLAUDE.md §5, modules.md §2).
    /// <paramref name="types"/> is a filtered selection, e.g. <c>Types.InAssembly(a).That().ResideInNamespace(…)</c>.
    /// </summary>
    public static TestResult DoNotDependOnInternalsOf(PredicateList types, IEnumerable<ModuleAssemblies> otherModules) =>
        types.ShouldNot().HaveDependencyOnAny(Solution.InternalTypeNames(otherModules)).GetResult();

    /// <summary>
    /// Synchronous module dependencies (module or Contracts → another module's Contracts) form an acyclic graph
    /// (modules.md §2). Returns one cycle as a path, or <see langword="null"/>.
    /// </summary>
    public static IReadOnlyList<string>? FindCycle(IReadOnlyDictionary<string, IReadOnlySet<string>> graph)
    {
        var visiting = new List<string>();
        var done = new HashSet<string>(StringComparer.Ordinal);

        IReadOnlyList<string>? Visit(string node)
        {
            var index = visiting.IndexOf(node);
            if (index >= 0)
            {
                return [.. visiting.Skip(index), node];
            }

            if (!done.Add(node))
            {
                return null;
            }

            visiting.Add(node);
            foreach (var next in graph.GetValueOrDefault(node) ?? new HashSet<string>())
            {
                if (Visit(next) is { } cycle)
                {
                    return cycle;
                }
            }

            visiting.RemoveAt(visiting.Count - 1);
            return null;
        }

        return graph.Keys.Order(StringComparer.Ordinal).Select(Visit).FirstOrDefault(cycle => cycle is not null);
    }

    /// <summary>Module → modules whose Contracts it (or its Contracts) references, from assembly metadata.</summary>
    /// <summary>
    /// Synchronous dependencies between modules (modules.md §2–§3): module M depends on O when any type of M (internals or
    /// Contracts) uses a <b>non-event</b> type of O's Contracts — an interface to call, a DTO, an id. Consuming O's
    /// integration events (<see cref="BuildingBlocks.Messaging.IIntegrationEvent"/>) is asynchronous (modules.md §4: the
    /// consumer needs the event's type, never a call into O) and creates no edge. Refined on 2026-12-13 (owner) when
    /// Billing started consuming FrontDesk's events while FrontDesk calls Billing at check-out (ADR-0016).
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlySet<string>> SyncDependencyGraph(IReadOnlyList<ModuleAssemblies> modules) =>
        modules.ToDictionary(
            module => module.Name,
            module => (IReadOnlySet<string>)modules
                .Where(other => other != module
                    && (DependsSynchronouslyOn(AllTypes(module.Internals), other.Contracts) || DependsSynchronouslyOn(AllTypes(module.Contracts), other.Contracts)))
                .Select(other => other.Name)
                .ToHashSet(StringComparer.Ordinal),
            StringComparer.Ordinal);

    /// <summary>Whether any of <paramref name="types"/> uses a non-event type of <paramref name="contracts"/>.</summary>
    public static bool DependsSynchronouslyOn(PredicateList types, System.Reflection.Assembly contracts) =>
        types.And().HaveDependencyOnAny(SyncContractTypeNames(contracts)).GetTypes().Any();

    /// <summary>Full names of a Contracts assembly's top-level types that are not integration events.</summary>
    public static string[] SyncContractTypeNames(System.Reflection.Assembly contracts) =>
        [.. contracts.GetTypes()
            .Where(type => type.Namespace is not null && !type.IsNested && !type.Name.StartsWith('<')
                && !typeof(BuildingBlocks.Messaging.IIntegrationEvent).IsAssignableFrom(type))
            .Select(type => type.FullName!)];
}
