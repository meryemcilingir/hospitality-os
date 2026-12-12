using FluentValidation;
using FluentValidation.Results;
using HospitalityOS.BuildingBlocks.Results;

namespace HospitalityOS.BuildingBlocks.Dispatching;

/// <summary>
/// Runs every FluentValidation validator registered for the request (one per command by convention, Q7). Any failure
/// short-circuits the handler with <see cref="ValidationFailedCode"/> and messages per camelCase field path.
/// </summary>
internal sealed class ValidationBehavior<TRequest, TResult>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResult>
    where TRequest : IRequest<TResult>
    where TResult : Result
{
    public const string ValidationFailedCode = "request.validation_failed";

    private readonly IValidator<TRequest>[] _validators = [.. validators];

    public async Task<TResult> HandleAsync(
        TRequest request,
        Func<CancellationToken, Task<TResult>> continuation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(continuation);
        if (_validators.Length == 0)
        {
            return await continuation(cancellationToken).ConfigureAwait(false);
        }

        var context = new ValidationContext<TRequest>(request);
        var failures = new List<ValidationFailure>();
        foreach (var validator in _validators)
        {
            var validation = await validator.ValidateAsync(context, cancellationToken).ConfigureAwait(false);
            failures.AddRange(validation.Errors);
        }

        if (failures.Count == 0)
        {
            return await continuation(cancellationToken).ConfigureAwait(false);
        }

        var fieldErrors = failures
            .GroupBy(failure => FieldPath.ToCamelCase(failure.PropertyName), StringComparer.Ordinal)
            .Select(group => KeyValuePair.Create(group.Key, group.Select(failure => failure.ErrorMessage).Distinct(StringComparer.Ordinal)));

        return ResultFactory.Failure<TResult>(
            Error.Validation(ValidationFailedCode, "One or more fields are invalid.", fieldErrors));
    }
}
