using System.Reflection;

namespace HospitalityOS.BuildingBlocks.Results;

/// <summary>
/// Creates a failed result of a type only known as a generic parameter (<see cref="Result"/> or
/// <see cref="Result{TValue}"/>). Pipeline behaviours use it to short-circuit a request without knowing its value type.
/// </summary>
public static class ResultFactory
{
    public static TResult Failure<TResult>(Error error)
        where TResult : Result
    {
        ArgumentNullException.ThrowIfNull(error);
        return FailureFactory<TResult>.Create(error);
    }

    // One factory per result type, built once with reflection and then called as a plain delegate.
    private static class FailureFactory<TResult>
        where TResult : Result
    {
        public static readonly Func<Error, TResult> Create = Build();

        private static Func<Error, TResult> Build()
        {
            var type = typeof(TResult);
            if (type == typeof(Result))
            {
                return error => (TResult)Result.Failure(error);
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Result<>))
            {
                var failure = typeof(Result)
                    .GetMethod(nameof(Result.Failure), genericParameterCount: 1, BindingFlags.Public | BindingFlags.Static, [typeof(Error)])!
                    .MakeGenericMethod(type.GetGenericArguments()[0]);
                return failure.CreateDelegate<Func<Error, TResult>>();
            }

            return _ => throw new NotSupportedException(
                $"Result type '{type.Name}' is not supported; use Result or Result<TValue>.");
        }
    }
}
