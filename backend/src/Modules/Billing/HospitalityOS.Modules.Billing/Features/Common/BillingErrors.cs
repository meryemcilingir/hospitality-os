using HospitalityOS.BuildingBlocks.Results;

namespace HospitalityOS.Modules.Billing.Features.Common;

/// <summary>Expected failures of the Billing features (codes <c>billing.*</c>).</summary>
internal static class BillingErrors
{
    public static readonly Error PropertyNotConfigured = Error.BusinessRule(
        "billing.property_not_configured",
        "The property's settings (currency) must be configured first.");

    public static readonly Error FolioNotFound = Error.NotFound("billing.folio_not_found", "The folio does not exist.");

    public static readonly Error EntryNotFound = Error.NotFound("billing.entry_not_found", "The folio entry does not exist.");

    public static readonly Error FolioClosed = Error.BusinessRule("billing.folio_closed", "The folio is closed and rejects postings (F6).");

    public static readonly Error CurrencyMismatch = Error.BusinessRule("billing.currency_mismatch", "Amounts must be in the folio currency (B4).");

    public static readonly Error AlreadyPosted = Error.Conflict("billing.already_posted", "This source has already been posted (B3).");

    public static readonly Error ReversalNotAllowed = Error.BusinessRule(
        "billing.reversal_not_allowed",
        "Only a charge or payment can be reversed, by at most its amount (B1).");

    public static readonly Error AlreadyReversed = Error.Conflict("billing.already_reversed", "This entry has already been reversed (B1).");

    public static readonly Error ReversalAboveLimit = Error.Forbidden(
        "billing.reversal_above_limit",
        "Reversals above the property's limit need a front office or general manager (B6).");

    public static readonly Error FolioChanged = Error.Conflict("billing.folio_changed", "The folio changed at the same time; reload and try again.");

    public static readonly Error BalanceNotZero = Error.BusinessRule(
        "billing.balance_not_zero",
        "The folio balance must be 0 to check out (F6); record the payment first.");
}
