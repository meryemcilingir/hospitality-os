using HospitalityOS.BuildingBlocks.Results;

namespace HospitalityOS.BuildingBlocks.Tests.Results;

public sealed class ResultFactoryTests
{
    private static readonly Error _error = Error.BusinessRule("billing.folio_closed", "The folio is closed.");

    [Fact]
    public void Failure_of_untyped_result_carries_the_error()
    {
        var result = ResultFactory.Failure<Result>(_error);

        Assert.True(result.IsFailure);
        Assert.Same(_error, result.Error);
    }

    [Fact]
    public void Failure_of_typed_result_has_the_requested_value_type()
    {
        var result = ResultFactory.Failure<Result<Guid>>(_error);

        Assert.IsType<Result<Guid>>(result);
        Assert.Same(_error, result.Error);
    }

    [Fact]
    public void Failure_of_custom_result_subclass_is_not_supported() =>
        Assert.Throws<NotSupportedException>(() => ResultFactory.Failure<CustomResult>(_error));

    private sealed class CustomResult() : Result(null);
}
