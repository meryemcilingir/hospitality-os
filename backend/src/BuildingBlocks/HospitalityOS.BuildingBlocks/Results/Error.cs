using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace HospitalityOS.BuildingBlocks.Results;

/// <summary>
/// An expected business failure: a stable machine-readable <see cref="Code"/>, a human-readable
/// <see cref="Message"/> and a <see cref="Type"/> that decides the HTTP status.
/// </summary>
/// <remarks>
/// Codes follow <c>&lt;area&gt;.&lt;snake_case&gt;</c>, e.g. <c>reservations.no_availability</c>.
/// Clients and tests rely on codes, never on messages. Messages must not contain personal data.
/// Validation errors may carry <see cref="FieldErrors"/> (field path → messages), returned to clients as
/// ProblemDetails <c>errors</c>.
/// </remarks>
[SuppressMessage(
    "Naming",
    "CA1716:Identifiers should not match keywords",
    Justification = "C#-only codebase; `Error` is the name fixed by docs/05-delivery/conventions.md.")]
public sealed partial record Error
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _noFieldErrors =
        FrozenDictionary<string, IReadOnlyList<string>>.Empty;

    private Error(string code, string message, ErrorType type, IReadOnlyDictionary<string, IReadOnlyList<string>>? fieldErrors = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (!CodePattern().IsMatch(code ?? string.Empty))
        {
            throw new ArgumentException(
                $"Error code '{code}' must have the form '<area>.<snake_case>', e.g. 'reservations.no_availability'.",
                nameof(code));
        }

        Code = code!;
        Message = message;
        Type = type;
        FieldErrors = fieldErrors ?? _noFieldErrors;
    }

    public string Code { get; }

    public string Message { get; }

    public ErrorType Type { get; }

    /// <summary>
    /// Messages per field path (camelCase, e.g. <c>guest.firstName</c>, <c>lines[0].amount</c>). Empty unless the
    /// error was created by <see cref="Validation(string, string, IEnumerable{KeyValuePair{string, IEnumerable{string}}})"/>.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> FieldErrors { get; }

    public static Error Validation(string code, string message) => new(code, message, ErrorType.Validation);

    /// <summary>A validation error with messages per field. The input is copied, so later changes do not leak in.</summary>
    public static Error Validation(string code, string message, IEnumerable<KeyValuePair<string, IEnumerable<string>>> fieldErrors)
    {
        ArgumentNullException.ThrowIfNull(fieldErrors);
        var copy = fieldErrors.ToFrozenDictionary(
            pair => pair.Key ?? throw new ArgumentException("Field path must not be null.", nameof(fieldErrors)),
            pair => (IReadOnlyList<string>)[.. pair.Value],
            StringComparer.Ordinal);
        return new(code, message, ErrorType.Validation, copy);
    }

    public static Error Unauthorized(string code, string message) => new(code, message, ErrorType.Unauthorized);

    public static Error Forbidden(string code, string message) => new(code, message, ErrorType.Forbidden);

    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);

    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);

    public static Error BusinessRule(string code, string message) => new(code, message, ErrorType.BusinessRule);

    public override string ToString() => $"{Type} {Code}: {Message}";

    [GeneratedRegex("^[a-z][a-z0-9-]*(\\.[a-z][a-z0-9_]*)+$")]
    private static partial Regex CodePattern();
}
