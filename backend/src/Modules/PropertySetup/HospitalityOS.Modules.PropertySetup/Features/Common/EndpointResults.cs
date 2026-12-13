using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace HospitalityOS.Modules.PropertySetup.Features.Common;

/// <summary>Result → HTTP for created resources.</summary>
internal static class EndpointResults
{
    /// <summary>Success → 201 Created at <c>{collection}/{id}</c> with the value.</summary>
    public static Results<Created<TValue>, ProblemHttpResult> ToCreated<TValue>(this Result<TValue> result, string collection, Func<TValue, Guid> id) =>
        result.ToHttpResult(value => TypedResults.Created($"{collection}/{id(value)}", value));
}
