using System.Diagnostics.CodeAnalysis;

namespace HospitalityOS.BuildingBlocks.Results;

/// <summary>
/// Outcome of an operation that can fail for an expected business reason.
/// Exceptions remain reserved for bugs and infrastructure failures.
/// </summary>
/// <remarks>
/// <see cref="Result{TValue}"/> derives from this type so cross-cutting code (pipeline behaviours, endpoint
/// mapping) can inspect success or failure without knowing the value type.
/// </remarks>
public class Result
{
    private static readonly Result _successResult = new(null);

    private readonly Error? _error;

    protected Result(Error? error) => _error = error;

    [MemberNotNullWhen(false, nameof(ErrorOrNull))]
    public bool IsSuccess => _error is null;

    [MemberNotNullWhen(true, nameof(ErrorOrNull))]
    public bool IsFailure => !IsSuccess;

    /// <summary>The failure. Reading it on a successful result is a bug and throws.</summary>
    public Error Error => _error ?? throw new InvalidOperationException("A successful result has no error.");

    /// <summary>The failure, or <see langword="null"/> on success. Useful for pattern matching.</summary>
    public Error? ErrorOrNull => _error;

    public static Result Success() => _successResult;

    public static Result Failure(Error error) => new(error ?? throw new ArgumentNullException(nameof(error)));

    public static Result<TValue> Success<TValue>(TValue value) => new(value);

    public static Result<TValue> Failure<TValue>(Error error) => new(error ?? throw new ArgumentNullException(nameof(error)));

    public static implicit operator Result(Error error) => Failure(error);

    public TOut Match<TOut>(Func<TOut> onSuccess, Func<Error, TOut> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);
        return IsSuccess ? onSuccess() : onFailure(_error!);
    }

    public override string ToString() => IsSuccess ? "Success" : $"Failure ({_error})";
}

/// <summary>Outcome carrying a value on success.</summary>
public sealed class Result<TValue> : Result
{
    private readonly TValue? _value;

    internal Result(TValue value)
        : base(null)
    {
        ArgumentNullException.ThrowIfNull(value);
        _value = value;
    }

    internal Result(Error error)
        : base(error)
    {
    }

    /// <summary>The value. Reading it on a failed result is a bug and throws.</summary>
    public TValue Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException($"A failed result has no value ({Error}).");

    public static implicit operator Result<TValue>(TValue value) => Success(value);

    public static implicit operator Result<TValue>(Error error) => Failure<TValue>(error);

    public TOut Match<TOut>(Func<TValue, TOut> onSuccess, Func<Error, TOut> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);
        return IsSuccess ? onSuccess(_value!) : onFailure(Error);
    }
}
