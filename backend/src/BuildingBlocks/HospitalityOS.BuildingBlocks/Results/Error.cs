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
/// </remarks>
[SuppressMessage(
    "Naming",
    "CA1716:Identifiers should not match keywords",
    Justification = "C#-only codebase; `Error` is the name fixed by docs/05-delivery/conventions.md.")]
public sealed partial record Error
{
    private Error(string code, string message, ErrorType type)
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
    }

    public string Code { get; }

    public string Message { get; }

    public ErrorType Type { get; }

    public static Error Validation(string code, string message) => new(code, message, ErrorType.Validation);

    public static Error Forbidden(string code, string message) => new(code, message, ErrorType.Forbidden);

    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);

    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);

    public static Error BusinessRule(string code, string message) => new(code, message, ErrorType.BusinessRule);

    public override string ToString() => $"{Type} {Code}: {Message}";

    [GeneratedRegex("^[a-z][a-z0-9-]*(\\.[a-z][a-z0-9_]*)+$")]
    private static partial Regex CodePattern();
}
