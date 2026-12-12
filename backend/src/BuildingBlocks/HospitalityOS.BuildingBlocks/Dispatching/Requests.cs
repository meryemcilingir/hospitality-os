using HospitalityOS.BuildingBlocks.Results;

namespace HospitalityOS.BuildingBlocks.Dispatching;

/// <summary>
/// A request handled by exactly one handler through the dispatcher pipeline. Use <see cref="ICommand{TResult}"/> or
/// <see cref="IQuery{TResult}"/>, never this interface directly.
/// </summary>
/// <typeparam name="TResult"><see cref="Result"/> (no value) or <see cref="Result{TValue}"/>.</typeparam>
#pragma warning disable CA1040 // Marker interfaces: the type parameter carries the contract.
public interface IRequest<TResult>
    where TResult : Result;

/// <summary>Changes state. Commands are named imperatively (<c>CheckInGuest</c>).</summary>
public interface ICommand<TResult> : IRequest<TResult>
    where TResult : Result;

/// <summary>Reads state without changing it. Queries are named <c>Get…</c> / <c>Search…</c>.</summary>
public interface IQuery<TResult> : IRequest<TResult>
    where TResult : Result;
#pragma warning restore CA1040
