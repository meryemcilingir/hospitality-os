namespace HospitalityOS.BuildingBlocks.Dispatching;

/// <summary>Names used in logs and spans. Never derived from request content, which may hold personal data.</summary>
internal static class RequestInfo<TRequest>
{
    private const string ModuleNamespacePrefix = "HospitalityOS.Modules.";

    public static readonly string Name = typeof(TRequest).Name;

    /// <summary>Module of the request, from its namespace (<c>HospitalityOS.Modules.&lt;Module&gt;.…</c>).</summary>
    public static readonly string Module = ResolveModule(typeof(TRequest).Namespace);

    public static readonly string Kind = typeof(TRequest).GetInterfaces()
        .Any(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ICommand<>))
        ? "command"
        : "query";

    private static string ResolveModule(string? ns)
    {
        if (ns is null || !ns.StartsWith(ModuleNamespacePrefix, StringComparison.Ordinal))
        {
            return "BuildingBlocks";
        }

        var rest = ns[ModuleNamespacePrefix.Length..];
        var dot = rest.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? rest : rest[..dot];
    }
}
