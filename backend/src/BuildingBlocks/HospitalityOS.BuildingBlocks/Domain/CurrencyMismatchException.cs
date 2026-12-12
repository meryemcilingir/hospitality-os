namespace HospitalityOS.BuildingBlocks.Domain;

/// <summary>
/// Thrown when two <see cref="Money"/> values in different currencies are combined or compared.
/// This is a bug, not a business failure: inputs in a foreign currency must be rejected at the boundary
/// with a <c>Result</c> (rule B4) before any arithmetic happens.
/// </summary>
public sealed class CurrencyMismatchException : InvalidOperationException
{
    public CurrencyMismatchException()
    {
    }

    public CurrencyMismatchException(string message)
        : base(message)
    {
    }

    public CurrencyMismatchException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public CurrencyMismatchException(string leftCurrency, string rightCurrency)
        : base($"Cannot combine amounts in different currencies: {leftCurrency} and {rightCurrency}.")
    {
        LeftCurrency = leftCurrency;
        RightCurrency = rightCurrency;
    }

    public string? LeftCurrency { get; }

    public string? RightCurrency { get; }
}
