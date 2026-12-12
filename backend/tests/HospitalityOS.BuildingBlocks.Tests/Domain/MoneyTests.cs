using System.Globalization;
using HospitalityOS.BuildingBlocks.Domain;

namespace HospitalityOS.BuildingBlocks.Tests.Domain;

public sealed class MoneyTests
{
    [Fact]
    public void Money_keeps_amount_and_upper_case_currency()
    {
        var money = Money.Of(120.5m, "eur");

        Assert.Equal(120.5m, money.Amount);
        Assert.Equal("EUR", money.Currency);
        Assert.Equal("120.5000 EUR", money.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("EU")]
    [InlineData("EURO")]
    [InlineData("E1R")]
    [InlineData("€€€")]
    [InlineData("ÜSD")]
    public void Money_with_invalid_currency_code_is_rejected(string currency) =>
        Assert.Throws<ArgumentException>(() => Money.Of(10m, currency));

    [Fact]
    public void Money_without_currency_is_rejected() =>
        Assert.Throws<ArgumentNullException>(() => Money.Of(10m, null!));

    [Fact]
    public void B4_amount_with_four_decimals_is_accepted() =>
        Assert.Equal(0.0001m, Money.Of(0.0001m, "EUR").Amount);

    [Fact]
    public void B4_amount_with_more_than_four_decimals_is_rejected_not_rounded() =>
        Assert.Throws<ArgumentException>(() => Money.Of(10.00001m, "EUR"));

    [Fact]
    public void B4_trailing_zeros_beyond_four_decimals_are_not_extra_precision() =>
        Assert.Equal(10m, Money.Of(10.000000m, "EUR").Amount);

    [Fact]
    public void B4_amount_at_numeric_19_4_limit_is_accepted()
    {
        Assert.Equal(Money.MaxAbsoluteAmount, Money.Of(Money.MaxAbsoluteAmount, "EUR").Amount);
        Assert.Equal(-Money.MaxAbsoluteAmount, Money.Of(-Money.MaxAbsoluteAmount, "EUR").Amount);
    }

    [Fact]
    public void B4_amount_beyond_numeric_19_4_is_rejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Money.Of(1_000_000_000_000_000m, "EUR"));

    [Fact]
    public void B4_sum_overflowing_numeric_19_4_is_rejected()
    {
        var max = Money.Of(Money.MaxAbsoluteAmount, "EUR");

        Assert.Throws<ArgumentOutOfRangeException>(() => max + Money.Of(0.0001m, "EUR"));
    }

    [Fact]
    public void Negative_amounts_are_allowed_for_reversals_and_refunds()
    {
        var charge = Money.Of(80m, "TRY");
        var reversal = -charge;

        Assert.True(reversal.IsNegative);
        Assert.True((charge + reversal).IsZero);
    }

    [Fact]
    public void Add_and_subtract_in_same_currency()
    {
        var room = Money.Of(100.25m, "EUR");
        var minibar = Money.Of(12.7550m, "EUR");

        Assert.Equal(Money.Of(113.005m, "EUR"), room + minibar);
        Assert.Equal(Money.Of(87.495m, "EUR"), room - minibar);
        Assert.Equal(room + minibar, Money.Add(room, minibar));
        Assert.Equal(room - minibar, Money.Subtract(room, minibar));
        Assert.Equal(-room, Money.Negate(room));
    }

    [Fact]
    public void Currency_mismatch_in_addition_throws()
    {
        var exception = Assert.Throws<CurrencyMismatchException>(() => Money.Of(10m, "EUR") + Money.Of(10m, "TRY"));

        Assert.Equal("EUR", exception.LeftCurrency);
        Assert.Equal("TRY", exception.RightCurrency);
    }

    [Fact]
    public void Currency_mismatch_in_subtraction_throws() =>
        Assert.Throws<CurrencyMismatchException>(() => Money.Of(10m, "EUR") - Money.Of(10m, "USD"));

    [Fact]
    public void Currency_mismatch_in_comparison_throws()
    {
        var eur = Money.Of(10m, "EUR");
        var gbp = Money.Of(10m, "GBP");

        Assert.Throws<CurrencyMismatchException>(() => eur < gbp);
        Assert.Throws<CurrencyMismatchException>(() => eur >= gbp);
        Assert.Throws<CurrencyMismatchException>(() => eur.CompareTo(gbp));
    }

    [Fact]
    public void Comparison_in_same_currency()
    {
        var small = Money.Of(10m, "EUR");
        var large = Money.Of(10.0001m, "EUR");

        Assert.True(small < large);
        Assert.True(large > small);
        Assert.True(small <= Money.Of(10m, "EUR"));
        Assert.True(large >= small);
        Assert.Equal(1, small.CompareTo(null));
    }

    [Fact]
    public void Equality_uses_amount_value_and_currency()
    {
        Assert.Equal(Money.Of(10.5m, "EUR"), Money.Of(10.5000m, "eur"));
        Assert.Equal(Money.Of(10.5m, "EUR").GetHashCode(), Money.Of(10.5000m, "EUR").GetHashCode());
        Assert.NotEqual(Money.Of(10m, "EUR"), Money.Of(10m, "USD"));
    }

    [Fact]
    public void Different_currencies_are_not_equal_and_do_not_throw_on_equality() =>
        Assert.False(Money.Of(0m, "EUR") == Money.Zero("USD"));

    [Theory]
    [InlineData("100.00", "3", "300.00")]
    [InlineData("100.00", "0.85", "85.00")]
    [InlineData("33.3333", "0.5", "16.6667")] // 16.66665 → half away from zero
    [InlineData("-33.3333", "0.5", "-16.6667")]
    [InlineData("10.00", "0.333333", "3.3333")]
    public void Multiply_rounds_half_away_from_zero_to_four_decimals(string amount, string factor, string expected)
    {
        var result = Money.Of(decimal.Parse(amount, CultureInfo.InvariantCulture), "EUR")
            .Multiply(decimal.Parse(factor, CultureInfo.InvariantCulture));

        Assert.Equal(Money.Of(decimal.Parse(expected, CultureInfo.InvariantCulture), "EUR"), result);
    }

    [Fact]
    public void Zero_is_zero_in_given_currency()
    {
        var zero = Money.Zero("chf");

        Assert.True(zero.IsZero);
        Assert.False(zero.IsNegative);
        Assert.Equal("CHF", zero.Currency);
    }

    [Fact]
    public void ToString_is_culture_invariant()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            Assert.Equal("1234.5000 TRY", Money.Of(1234.5m, "try").ToString());
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
