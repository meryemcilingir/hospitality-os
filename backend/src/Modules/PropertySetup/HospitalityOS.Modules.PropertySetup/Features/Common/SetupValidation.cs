using FluentValidation;

namespace HospitalityOS.Modules.PropertySetup.Features.Common;

/// <summary>Shared FluentValidation rules of the PropertySetup commands.</summary>
internal static class SetupValidation
{
    public static IRuleBuilderOptions<T, string> Name<T>(this IRuleBuilder<T, string> rule, int maxLength) =>
        rule.NotEmpty().Must(value => value is null || value.Trim().Length <= maxLength)
            .WithMessage($"At most {maxLength} characters.");

    public static IRuleBuilderOptions<T, IReadOnlyList<string>?> TextList<T>(this IRuleBuilder<T, IReadOnlyList<string>?> rule, int maxItems, int maxItemLength) =>
        rule.Must(values => values is null || values.Count <= maxItems)
            .WithMessage($"At most {maxItems} items.")
            .Must(values => values is null || values.All(value => value is not null && value.Trim().Length is > 0 && value.Trim().Length <= maxItemLength))
            .WithMessage($"Items are 1–{maxItemLength} characters.");
}
