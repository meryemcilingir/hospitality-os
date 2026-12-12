using System.Collections.Concurrent;
using System.Diagnostics;
using HospitalityOS.BuildingBlocks.Results;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.BuildingBlocks.Dispatching;

/// <summary>
/// Resolves the handler and the behaviours for a request from the current scope and runs them as one chain.
/// About 100 lines on purpose (ADR-0008): no notifications, no streaming, no reflection per call.
/// </summary>
internal sealed class Dispatcher(IServiceProvider serviceProvider) : IDispatcher
{
    public Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken)
        where TResult : Result => DispatchAsync(command, cancellationToken);

    public Task<TResult> QueryAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken)
        where TResult : Result => DispatchAsync(query, cancellationToken);

    private Task<TResult> DispatchAsync<TResult>(IRequest<TResult> request, CancellationToken cancellationToken)
        where TResult : Result
    {
        ArgumentNullException.ThrowIfNull(request);
        return RequestInvoker<TResult>.For(request.GetType()).InvokeAsync(request, serviceProvider, cancellationToken);
    }
}

/// <summary>Bridges from the runtime request type to strongly typed handler and behaviour resolution.</summary>
internal abstract class RequestInvoker<TResult>
    where TResult : Result
{
    // Per result type and request type: built once with reflection, then reused.
    private static readonly ConcurrentDictionary<Type, RequestInvoker<TResult>> _invokers = new();

    public static RequestInvoker<TResult> For(Type requestType) =>
        _invokers.GetOrAdd(
            requestType,
            static type => (RequestInvoker<TResult>)Activator.CreateInstance(
                typeof(RequestInvoker<,>).MakeGenericType(type, typeof(TResult)))!);

    public abstract Task<TResult> InvokeAsync(IRequest<TResult> request, IServiceProvider serviceProvider, CancellationToken cancellationToken);
}

internal sealed class RequestInvoker<TRequest, TResult> : RequestInvoker<TResult>
    where TRequest : IRequest<TResult>
    where TResult : Result
{
    public override async Task<TResult> InvokeAsync(
        IRequest<TResult> request,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
    {
        var typedRequest = (TRequest)request;
        var handler = serviceProvider.GetService<IRequestHandler<TRequest, TResult>>()
            ?? throw new InvalidOperationException(
                $"No handler is registered for {RequestInfo<TRequest>.Kind} '{typeof(TRequest).FullName}'. " +
                "Register the module's handlers with AddRequestHandlers(assembly).");

        // Registration order is pipeline order: the first behaviour is the outermost.
        Func<CancellationToken, Task<TResult>> next = token => handler.HandleAsync(typedRequest, token);
        foreach (var behavior in serviceProvider.GetServices<IPipelineBehavior<TRequest, TResult>>().Reverse())
        {
            var inner = next;
            next = token => behavior.HandleAsync(typedRequest, inner, token);
        }

        using var activity = DispatcherDiagnostics.ActivitySource.StartActivity(
            $"{RequestInfo<TRequest>.Kind} {RequestInfo<TRequest>.Name}",
            ActivityKind.Internal);
        activity?.SetTag("hospitalityos.module", RequestInfo<TRequest>.Module);
        activity?.SetTag("hospitalityos.request", RequestInfo<TRequest>.Name);

        try
        {
            var result = await next(cancellationToken).ConfigureAwait(false);
            if (result.IsFailure)
            {
                // An expected business failure is not a span error; the code makes it searchable.
                activity?.SetTag("hospitalityos.error_code", result.Error.Code);
            }

            return result;
        }
        catch (Exception exception)
        {
            activity?.AddException(exception);
            activity?.SetStatus(ActivityStatusCode.Error);
            throw;
        }
    }
}
