namespace HospitalityOS.Modules.PropertySetup.Domain;

/// <summary>Guards for names and lists. Feature validators return friendly errors first; these protect the invariants.</summary>
internal static class SetupText
{
    public static string Require(string value, int maxLength)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new ArgumentException($"Value must be at most {maxLength} characters.", nameof(value));
        }

        return trimmed;
    }

    public static string? Optional(string? value, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? null : Require(value, maxLength);

    /// <summary>Trimmed, without blanks and duplicates (case-insensitive), in the given order.</summary>
    public static string[] List(IEnumerable<string>? values, int maxItems, int maxItemLength)
    {
        var list = (values ?? [])
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => Require(value, maxItemLength))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (list.Length > maxItems)
        {
            throw new ArgumentException($"At most {maxItems} items are allowed.", nameof(values));
        }

        return list;
    }
}
