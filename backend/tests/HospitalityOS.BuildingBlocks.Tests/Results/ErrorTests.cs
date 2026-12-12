using HospitalityOS.BuildingBlocks.Results;

namespace HospitalityOS.BuildingBlocks.Tests.Results;

public sealed class ErrorTests
{
    public static TheoryData<Func<string, string, Error>, ErrorType> Factories => new()
    {
        { Error.Validation, ErrorType.Validation },
        { Error.Unauthorized, ErrorType.Unauthorized },
        { Error.Forbidden, ErrorType.Forbidden },
        { Error.NotFound, ErrorType.NotFound },
        { Error.Conflict, ErrorType.Conflict },
        { Error.BusinessRule, ErrorType.BusinessRule },
    };

    [Theory]
    [MemberData(nameof(Factories))]
    public void Error_factory_sets_code_message_and_type(Func<string, string, Error> factory, ErrorType expected)
    {
        var error = factory("reservations.no_availability", "No rooms left for the selected dates.");

        Assert.Equal("reservations.no_availability", error.Code);
        Assert.Equal("No rooms left for the selected dates.", error.Message);
        Assert.Equal(expected, error.Type);
    }

    [Theory]
    [InlineData("reservations.no_availability")]
    [InlineData("billing.folio_closed")]
    [InlineData("guest-services.request_not_open")]
    [InlineData("general.not_found")]
    public void Error_code_in_area_dot_snake_case_is_accepted(string code) =>
        Assert.Equal(code, Error.Conflict(code, "message").Code);

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("NoAvailability")]
    [InlineData("reservations")]
    [InlineData("Reservations.no_availability")]
    [InlineData("reservations.NoAvailability")]
    [InlineData("reservations.no availability")]
    [InlineData("reservations.")]
    public void Error_code_with_wrong_format_is_rejected(string code) =>
        Assert.Throws<ArgumentException>(() => Error.Conflict(code, "message"));

    [Fact]
    public void Error_code_null_is_rejected() =>
        Assert.Throws<ArgumentException>(() => Error.Conflict(null!, "message"));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Error_without_message_is_rejected(string message) =>
        Assert.Throws<ArgumentException>(() => Error.NotFound("rooms.not_found", message));

    [Fact]
    public void Errors_with_same_values_are_equal()
    {
        Assert.Equal(Error.NotFound("rooms.not_found", "Room not found."), Error.NotFound("rooms.not_found", "Room not found."));
        Assert.NotEqual(Error.NotFound("rooms.not_found", "Room not found."), Error.Conflict("rooms.not_found", "Room not found."));
    }

    [Fact]
    public void Validation_error_carries_a_copy_of_field_errors()
    {
        var source = new Dictionary<string, IEnumerable<string>> { ["nights"] = ["Must be at least 1."] };

        var error = Error.Validation("request.validation_failed", "One or more fields are invalid.", source);
        source["nights"] = ["changed"];
        source["arrival"] = ["added"];

        Assert.Equal(ErrorType.Validation, error.Type);
        var field = Assert.Single(error.FieldErrors);
        Assert.Equal("nights", field.Key);
        Assert.Equal(["Must be at least 1."], field.Value);
    }

    [Fact]
    public void Errors_without_field_errors_have_an_empty_map() =>
        Assert.Empty(Error.Conflict("reservations.stale_version", "Reload and try again.").FieldErrors);
}
