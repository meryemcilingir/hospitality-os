namespace HospitalityOS.BuildingBlocks.Dispatching;

/// <summary>Converts C# property paths to the JSON (camelCase) paths clients see: <c>Guest.FirstName</c> → <c>guest.firstName</c>.</summary>
internal static class FieldPath
{
    public static string ToCamelCase(string? propertyPath)
    {
        if (string.IsNullOrEmpty(propertyPath))
        {
            return string.Empty;
        }

        var segments = propertyPath.Split('.');
        for (var i = 0; i < segments.Length; i++)
        {
            var segment = segments[i];
            if (segment.Length > 0 && char.IsUpper(segment[0]))
            {
                segments[i] = string.Concat(char.ToLowerInvariant(segment[0]).ToString(), segment.AsSpan(1));
            }
        }

        return string.Join('.', segments);
    }
}
