namespace HospitalityOS.Modules.Reservations.Domain.Rates;

/// <summary>Guard for codes and names. Feature validators return friendly errors first; this protects the invariant.</summary>
internal static class RateText
{
    public static string Require(string value, int maxLength)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength
            ? trimmed
            : throw new ArgumentException($"Value must be at most {maxLength} characters.", nameof(value));
    }
}
