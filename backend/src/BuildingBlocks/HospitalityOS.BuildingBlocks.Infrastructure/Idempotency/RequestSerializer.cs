using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using HospitalityOS.BuildingBlocks.Results;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Idempotency;

/// <summary>Request fingerprint and result (de)serialisation for the idempotency behaviour.</summary>
internal static class RequestSerializer
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>SHA-256 of the command as JSON: two requests are "the same" when every property is equal.</summary>
    public static byte[] Hash<TRequest>(TRequest request) =>
        SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request, Options));
}

/// <summary>Stores the value of a successful <see cref="Result"/>/<see cref="Result{TValue}"/> and rebuilds it on replay.</summary>
internal static class ResultSerializer<TResult>
    where TResult : Result
{
    private static readonly Type? _valueType =
        typeof(TResult).IsGenericType && typeof(TResult).GetGenericTypeDefinition() == typeof(Result<>)
            ? typeof(TResult).GetGenericArguments()[0]
            : null;

    private static readonly MethodInfo? _success = _valueType is null
        ? null
        : typeof(Result).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(method => method is { Name: nameof(Result.Success), IsGenericMethodDefinition: true })
            .MakeGenericMethod(_valueType);

    public static string Serialize(TResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (_valueType is null)
        {
            return "null";
        }

        var value = typeof(TResult).GetProperty(nameof(Result<int>.Value))!.GetValue(result);
        return JsonSerializer.Serialize(value, _valueType, RequestSerializer.Options);
    }

    public static TResult Deserialize(string json)
    {
        if (_valueType is null)
        {
            return (TResult)Result.Success();
        }

        var value = JsonSerializer.Deserialize(json, _valueType, RequestSerializer.Options)
            ?? throw new InvalidOperationException($"The stored idempotent result of type {_valueType.Name} is null.");
        return (TResult)_success!.Invoke(null, [value])!;
    }
}
