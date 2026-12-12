using System.Diagnostics;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.Modules.Testing.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HospitalityOS.BuildingBlocks.Tests.Dispatching;

public sealed class DispatcherTests : IDisposable
{
    private readonly TestLoggerProvider _logs = new();
    private readonly CallLog _callLog = new();
    private readonly ServiceProvider _root;
    private readonly IServiceScope _scope;

    public DispatcherTests()
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Debug).AddProvider(_logs));
        services.AddSingleton(_callLog);
        services.AddDispatcher();
        services.AddRequestHandlers(typeof(DispatcherTests).Assembly);
        _root = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        _scope = _root.CreateScope();
    }

    private IDispatcher Dispatcher => _scope.ServiceProvider.GetRequiredService<IDispatcher>();

    public void Dispose()
    {
        _scope.Dispose();
        _root.Dispose();
        _logs.Dispose();
    }

    [Fact]
    public async Task Command_reaches_its_handler_and_returns_its_value()
    {
        var result = await Dispatcher.SendAsync(new CreateBooking("Ada", 2), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(CreateBookingHandler.CreatedId, result.Value);
        Assert.Equal(["handler"], _callLog.Entries);
    }

    [Fact]
    public async Task Business_failure_from_handler_is_returned_unchanged()
    {
        var result = await Dispatcher.SendAsync(new CreateBooking("Ada", 13), TestContext.Current.CancellationToken);

        Assert.Equal("testing.unlucky_stay", result.Error.Code);
    }

    [Fact]
    public async Task Untyped_result_command_is_supported()
    {
        var success = await Dispatcher.SendAsync(new CancelBooking(Guid.NewGuid()), TestContext.Current.CancellationToken);
        var failure = await Dispatcher.SendAsync(new CancelBooking(Guid.Empty), TestContext.Current.CancellationToken);

        Assert.True(success.IsSuccess);
        Assert.Equal(ErrorType.NotFound, failure.Error.Type);
    }

    [Fact]
    public async Task Query_goes_through_the_pipeline_with_the_callers_cancellation_token()
    {
        var result = await Dispatcher.QueryAsync(new GetBookingCount(), TestContext.Current.CancellationToken);
        Assert.Equal(42, result.Value);

        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => Dispatcher.QueryAsync(new GetBookingCount(), cancelled.Token));
    }

    [Fact]
    public async Task Invalid_command_is_rejected_before_the_handler_runs()
    {
        var result = await Dispatcher.SendAsync(new CreateBooking("", 0), TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("request.validation_failed", result.Error.Code);
        Assert.Equal(["guestName", "nights"], result.Error.FieldErrors.Keys.Order(StringComparer.Ordinal));
        Assert.Empty(_callLog.Entries);
    }

    [Fact]
    public async Task Validation_merges_all_validators_and_uses_camel_case_field_paths()
    {
        var result = await Dispatcher.SendAsync(
            new UpdateGuestAddress(new Address(Street: "", PostalCode: "")),
            TestContext.Current.CancellationToken);

        Assert.Equal(["address.postalCode", "address.street"], result.Error.FieldErrors.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["Street is required.", "Street is too short."], result.Error.FieldErrors["address.street"]);
    }

    [Fact]
    public async Task Command_without_handler_is_a_bug_and_throws()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Dispatcher.SendAsync(new OrphanCommand(), TestContext.Current.CancellationToken));

        Assert.Contains(nameof(OrphanCommand), exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Handler_exception_propagates_to_the_caller() =>
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Dispatcher.SendAsync(new ExplodingCommand(), TestContext.Current.CancellationToken));

    [Fact]
    public void Registering_the_same_handlers_twice_fails_fast()
    {
        var services = new ServiceCollection();
        services.AddRequestHandlers(typeof(DispatcherTests).Assembly);

        var exception = Assert.Throws<InvalidOperationException>(() => services.AddRequestHandlers(typeof(DispatcherTests).Assembly));
        Assert.Contains("exactly one handler", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Behaviour_constrained_to_commands_runs_for_commands_only()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(_callLog);
        services.AddDispatcher();
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(CommandOnlyBehavior<,>));
        services.AddRequestHandlers(typeof(DispatcherTests).Assembly);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();

        await dispatcher.QueryAsync(new GetBookingCount(), TestContext.Current.CancellationToken);
        Assert.Equal(["handler"], _callLog.Entries);

        _callLog.Entries.Clear();
        await dispatcher.SendAsync(new CreateBooking("Ada", 1), TestContext.Current.CancellationToken);
        Assert.Equal(["command-only", "handler"], _callLog.Entries);
    }

    [Fact]
    public async Task Business_failure_is_logged_with_code_module_and_request_name_but_not_request_content()
    {
        await Dispatcher.SendAsync(new CreateBooking("Ada Lovelace", 13), TestContext.Current.CancellationToken);

        var entry = Assert.Single(_logs.Entries, entry => entry.Level == LogLevel.Information);
        Assert.Equal("testing.unlucky_stay", entry.Properties["ErrorCode"]);
        Assert.Equal("Testing", entry.Properties["Module"]);
        Assert.Equal(nameof(CreateBooking), entry.Properties["RequestName"]);
        Assert.DoesNotContain(_logs.Entries, log => log.Message.Contains("Ada Lovelace", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Success_is_logged_at_debug_level()
    {
        await Dispatcher.SendAsync(new CreateBooking("Ada", 1), TestContext.Current.CancellationToken);

        var entry = Assert.Single(_logs.Entries);
        Assert.Equal(LogLevel.Debug, entry.Level);
        Assert.Equal(nameof(CreateBooking), entry.Properties["RequestName"]);
    }

    [Fact]
    public async Task Each_request_gets_a_dispatcher_span_with_module_and_error_code()
    {
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == DispatcherDiagnostics.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = spans.Add,
        };
        ActivitySource.AddActivityListener(listener);

        await Dispatcher.SendAsync(new CreateBooking("Ada", 13), TestContext.Current.CancellationToken);

        var span = Assert.Single(spans);
        Assert.Equal("command CreateBooking", span.DisplayName);
        Assert.Equal("Testing", span.GetTagItem("hospitalityos.module"));
        Assert.Equal("testing.unlucky_stay", span.GetTagItem("hospitalityos.error_code"));
        Assert.Equal(ActivityStatusCode.Unset, span.Status);
    }

    [Fact]
    public async Task Exception_marks_the_dispatcher_span_as_error()
    {
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == DispatcherDiagnostics.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = spans.Add,
        };
        ActivitySource.AddActivityListener(listener);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Dispatcher.SendAsync(new ExplodingCommand(), TestContext.Current.CancellationToken));

        Assert.Equal(ActivityStatusCode.Error, Assert.Single(spans).Status);
    }
}
