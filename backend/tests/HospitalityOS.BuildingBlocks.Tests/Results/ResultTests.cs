using HospitalityOS.BuildingBlocks.Results;

namespace HospitalityOS.BuildingBlocks.Tests.Results;

public sealed class ResultTests
{
    private static readonly Error _noAvailability =
        Error.BusinessRule("reservations.no_availability", "No rooms left for the selected dates.");

    [Fact]
    public void Success_has_no_error()
    {
        var result = Result.Success();

        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Null(result.ErrorOrNull);
        Assert.Throws<InvalidOperationException>(() => result.Error);
    }

    [Fact]
    public void Failure_carries_error()
    {
        var result = Result.Failure(_noAvailability);

        Assert.True(result.IsFailure);
        Assert.False(result.IsSuccess);
        Assert.Same(_noAvailability, result.Error);
    }

    [Fact]
    public void Failure_without_error_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => Result.Failure(null!));
        Assert.Throws<ArgumentNullException>(() => Result.Failure<int>(null!));
    }

    [Fact]
    public void Error_converts_implicitly_to_failed_result()
    {
        Result result = _noAvailability;

        Assert.Same(_noAvailability, result.Error);
    }

    [Fact]
    public void Generic_success_carries_value()
    {
        Result<string> result = "R-1001";

        Assert.True(result.IsSuccess);
        Assert.Equal("R-1001", result.Value);
        Assert.Throws<InvalidOperationException>(() => result.Error);
    }

    [Fact]
    public void Generic_failure_throws_when_value_is_read()
    {
        Result<string> result = _noAvailability;

        Assert.True(result.IsFailure);
        Assert.Same(_noAvailability, result.Error);
        var exception = Assert.Throws<InvalidOperationException>(() => result.Value);
        Assert.Contains("reservations.no_availability", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Generic_success_with_null_value_is_rejected() =>
        Assert.Throws<ArgumentNullException>(() => Result.Success<string>(null!));

    [Fact]
    public void Generic_result_is_inspectable_as_non_generic_result()
    {
        Result untyped = Result.Failure<int>(_noAvailability);

        Assert.True(untyped.IsFailure);
        Assert.Equal("reservations.no_availability", untyped.Error.Code);
    }

    [Fact]
    public void Match_calls_the_branch_for_the_outcome()
    {
        Result<int> success = 3;
        Result<int> failure = _noAvailability;

        Assert.Equal("nights: 3", success.Match(nights => $"nights: {nights}", error => error.Code));
        Assert.Equal("reservations.no_availability", failure.Match(nights => $"nights: {nights}", error => error.Code));
        Assert.Equal("ok", Result.Success().Match(() => "ok", error => error.Code));
        Assert.Equal("reservations.no_availability", Result.Failure(_noAvailability).Match(() => "ok", error => error.Code));
    }
}
