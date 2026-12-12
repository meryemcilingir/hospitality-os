using System.Diagnostics;
using System.Text.Json;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.BuildingBlocks.Tests.Http;

public sealed class ErrorHttpMappingTests : IDisposable
{
    private readonly ServiceProvider _services = new ServiceCollection()
        .AddLogging()
        .AddHospitalityProblemDetails()
        .BuildServiceProvider();

    public void Dispose() => _services.Dispose();

    [Theory]
    [InlineData(ErrorType.Validation, 400)]
    [InlineData(ErrorType.Unauthorized, 401)]
    [InlineData(ErrorType.Forbidden, 403)]
    [InlineData(ErrorType.NotFound, 404)]
    [InlineData(ErrorType.Conflict, 409)]
    [InlineData(ErrorType.BusinessRule, 422)]
    public void Each_error_type_has_one_status_code(ErrorType type, int expected) =>
        Assert.Equal(expected, ErrorHttpMapping.StatusCodeFor(type));

    [Fact]
    public async Task Failure_becomes_problem_details_with_code_detail_and_trace_id()
    {
        using var activity = new Activity("request").Start();
        var result = Result.Failure<Guid>(Error.BusinessRule("reservations.no_availability", "No rooms left for the selected dates."));

        var (status, contentType, body) = await ExecuteAsync(result.ToHttpResult());

        Assert.Equal(422, status);
        Assert.Equal("application/problem+json", contentType);
        Assert.Equal(422, body.GetProperty("status").GetInt32());
        Assert.Equal("reservations.no_availability", body.GetProperty("code").GetString());
        Assert.Equal("No rooms left for the selected dates.", body.GetProperty("detail").GetString());
        Assert.Equal(activity.TraceId.ToHexString(), body.GetProperty("traceId").GetString());
        Assert.False(body.TryGetProperty("errors", out _));
    }

    [Fact]
    public async Task Validation_failure_lists_field_errors()
    {
        var error = Error.Validation(
            "request.validation_failed",
            "One or more fields are invalid.",
            new Dictionary<string, IEnumerable<string>> { ["guest.firstName"] = ["Required."], ["nights"] = ["Must be at least 1."] });

        var (status, _, body) = await ExecuteAsync(Result.Failure(error).ToHttpResult());

        Assert.Equal(400, status);
        var errors = body.GetProperty("errors");
        Assert.Equal("Required.", errors.GetProperty("guest.firstName")[0].GetString());
        Assert.Equal("Must be at least 1.", errors.GetProperty("nights")[0].GetString());
    }

    [Fact]
    public async Task Success_maps_to_ok_with_value_or_no_content()
    {
        var (okStatus, _, okBody) = await ExecuteAsync(Result.Success(new BookingDto("R-1001")).ToHttpResult());
        var (noContentStatus, _, _) = await ExecuteAsync(Result.Success().ToHttpResult());

        Assert.Equal(200, okStatus);
        Assert.Equal("R-1001", okBody.GetProperty("number").GetString());
        Assert.Equal(204, noContentStatus);
    }

    [Fact]
    public async Task Success_can_map_to_a_custom_result()
    {
        var result = Result.Success(new BookingDto("R-1001"))
            .ToHttpResult(booking => TypedResults.Created($"/api/reservations/{booking.Number}", booking));

        var (status, _, _) = await ExecuteAsync(result);

        Assert.Equal(201, status);
    }

    [Fact]
    public async Task Unhandled_exception_problem_gets_a_stable_code_and_trace_id()
    {
        var context = CreateContext();
        context.Response.StatusCode = 500;
        var writer = _services.GetRequiredService<IProblemDetailsService>();

        await writer.WriteAsync(new ProblemDetailsContext { HttpContext = context });

        var body = await ReadBodyAsync(context);
        Assert.Equal("server.unexpected_error", body.GetProperty("code").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("traceId").GetString()));
    }

    private async Task<(int Status, string? ContentType, JsonElement Body)> ExecuteAsync(IResult result)
    {
        var context = CreateContext();
        await result.ExecuteAsync(context);
        var body = context.Response.Body.Length == 0 ? default : await ReadBodyAsync(context);
        return (context.Response.StatusCode, context.Response.ContentType, body);
    }

    private DefaultHttpContext CreateContext() => new()
    {
        RequestServices = _services,
        Response = { Body = new MemoryStream() },
    };

    private static async Task<JsonElement> ReadBodyAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(context.Response.Body, cancellationToken: TestContext.Current.CancellationToken);
        return document.RootElement.Clone();
    }

    private sealed record BookingDto(string Number);
}
