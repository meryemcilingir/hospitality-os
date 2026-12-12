namespace HospitalityOS.Modules.Platform.Domain;

/// <summary>Guard for display names. Feature validators return friendly errors first; this protects the invariant.</summary>
internal static class PlatformNames
{
    public static string Require(string name, int maxLength)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var trimmed = name.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new ArgumentException($"Name must be at most {maxLength} characters.", nameof(name));
        }

        return trimmed;
    }
}
