using System.Globalization;
using FluentValidation;
using HospitalityOS.BuildingBlocks.Domain;

namespace HospitalityOS.BuildingBlocks.Api;

/// <summary>
/// Money on the wire (conventions.md §3): <c>{ "amount": "120.0000", "currency": "EUR" }</c>. The amount is a string so
/// JavaScript clients never round it through a float; requests may send fewer decimals (<c>"120.5"</c>).
/// </summary>
public sealed record MoneyDto(string Amount, string Currency)
{
    public static MoneyDto From(Money money)
    {
        ArgumentNullException.ThrowIfNull(money);
        return new MoneyDto(money.Amount.ToString("0.0000", CultureInfo.InvariantCulture), money.Currency);
    }

    /// <summary>The value, or <see langword="null"/> when amount or currency is malformed (more than 4 decimals, out of range).</summary>
    public Money? ToMoneyOrNull() => TryParseAmount(Amount, out var amount) && IsCurrency(Currency) ? Money.Of(amount, Currency) : null;

    /// <summary>Invariant decimal with at most <see cref="Money.Scale"/> decimals that fits <c>numeric(19,4)</c>.</summary>
    public static bool TryParseAmount(string? text, out decimal amount)
    {
        amount = 0m;
        return text is { Length: > 0 and <= 32 }
            && decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount)
            && decimal.Round(amount, Money.Scale) == amount
            && Math.Abs(amount) <= Money.MaxAbsoluteAmount;
    }

    public static bool IsCurrency(string? currency) => currency is { Length: 3 } && currency.All(char.IsAsciiLetter);
}

/// <summary>FluentValidation rules for money input.</summary>
public static class MoneyValidation
{
    /// <summary>A well-formed <see cref="MoneyDto"/> whose amount is greater than zero.</summary>
    public static IRuleBuilderOptions<T, MoneyDto?> PositiveMoney<T>(this IRuleBuilder<T, MoneyDto?> rule) =>
        rule.NotNull()
            .Must(money => money is null || MoneyDto.IsCurrency(money.Currency))
            .WithMessage("Currency must be a three-letter ISO 4217 code.")
            .Must(money => money is null || (MoneyDto.TryParseAmount(money.Amount, out var amount) && amount > 0m))
            .WithMessage("Amount must be a positive decimal with at most 4 decimal places.");

    /// <summary>A decimal string with at most 4 decimals that is zero or more.</summary>
    public static IRuleBuilderOptions<T, string> NonNegativeAmount<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .Must(text => MoneyDto.TryParseAmount(text, out var amount) && amount >= 0m)
            .WithMessage("Amount must be a non-negative decimal with at most 4 decimal places.");
}
