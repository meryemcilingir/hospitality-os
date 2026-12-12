using System.Globalization;

namespace HospitalityOS.BuildingBlocks.Domain;

/// <summary>
/// An amount together with its ISO 4217 currency code. Stored as <c>numeric(19,4)</c> + <c>char(3)</c>.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Amounts have at most <see cref="Scale"/> decimal places and fit <c>numeric(19,4)</c> (rule B4);
/// anything else is rejected, never silently rounded.</item>
/// <item>Negative amounts are allowed: reversals and refunds are negative entries (append-only folio).</item>
/// <item>Arithmetic and comparison across currencies throw <see cref="CurrencyMismatchException"/>.</item>
/// <item>The only rounding is in <see cref="Multiply"/>: half away from zero, to <see cref="Scale"/> places.</item>
/// </list>
/// Properties are get-only, so a <c>with</c> expression cannot bypass validation.
/// </remarks>
public sealed record Money : IComparable<Money>
{
    /// <summary>Decimal places kept, matching the <c>numeric(19,4)</c> column.</summary>
    public const int Scale = 4;

    /// <summary>Largest absolute amount that fits <c>numeric(19,4)</c>: 15 integer digits, 4 decimals.</summary>
    public const decimal MaxAbsoluteAmount = 999_999_999_999_999.9999m;

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    /// <summary>Upper-case ISO 4217 alphabetic code, e.g. <c>EUR</c>.</summary>
    public string Currency { get; }

    public bool IsZero => Amount == 0m;

    public bool IsNegative => Amount < 0m;

    /// <summary>Creates a money value, validating scale, range and currency format.</summary>
    /// <exception cref="ArgumentException">Invalid currency code, more than four decimals, or out of range.</exception>
    public static Money Of(decimal amount, string currency)
    {
        var code = NormalizeCurrency(currency);

        if (decimal.Round(amount, Scale) != amount)
        {
            throw new ArgumentException(
                $"Amount {amount.ToString(CultureInfo.InvariantCulture)} has more than {Scale} decimal places.",
                nameof(amount));
        }

        if (Math.Abs(amount) > MaxAbsoluteAmount)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Amount does not fit numeric(19,4).");
        }

        return new Money(amount, code);
    }

    public static Money Zero(string currency) => Of(0m, currency);

    public static Money operator +(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return Of(left.Amount + right.Amount, left.Currency);
    }

    public static Money operator -(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return Of(left.Amount - right.Amount, left.Currency);
    }

    public static Money operator -(Money value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new Money(-value.Amount, value.Currency);
    }

    public static bool operator <(Money left, Money right) => Compare(left, right) < 0;

    public static bool operator >(Money left, Money right) => Compare(left, right) > 0;

    public static bool operator <=(Money left, Money right) => Compare(left, right) <= 0;

    public static bool operator >=(Money left, Money right) => Compare(left, right) >= 0;

    public static Money Add(Money left, Money right) => left + right;

    public static Money Subtract(Money left, Money right) => left - right;

    public static Money Negate(Money value) => -value;

    /// <summary>
    /// Multiplies by a factor (e.g. nights, quantity, 0.85 for 15 % off) and rounds the result half away
    /// from zero to <see cref="Scale"/> decimal places.
    /// </summary>
    public Money Multiply(decimal factor) =>
        Of(decimal.Round(Amount * factor, Scale, MidpointRounding.AwayFromZero), Currency);

    public int CompareTo(Money? other)
    {
        if (other is null)
        {
            return 1;
        }

        EnsureSameCurrency(this, other);
        return Amount.CompareTo(other.Amount);
    }

    /// <summary>Invariant, four decimals: <c>120.5000 EUR</c>. Display formatting is the UI's job.</summary>
    public override string ToString() =>
        $"{Amount.ToString("0.0000", CultureInfo.InvariantCulture)} {Currency}";

    private static int Compare(Money left, Money right)
    {
        ArgumentNullException.ThrowIfNull(left);
        return left.CompareTo(right ?? throw new ArgumentNullException(nameof(right)));
    }

    private static void EnsureSameCurrency(Money left, Money right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        if (!string.Equals(left.Currency, right.Currency, StringComparison.Ordinal))
        {
            throw new CurrencyMismatchException(left.Currency, right.Currency);
        }
    }

    private static string NormalizeCurrency(string currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        if (currency.Length != 3 || !currency.All(char.IsAsciiLetter))
        {
            throw new ArgumentException(
                $"Currency '{currency}' is not a three-letter ISO 4217 code.",
                nameof(currency));
        }

        return currency.ToUpperInvariant();
    }
}
