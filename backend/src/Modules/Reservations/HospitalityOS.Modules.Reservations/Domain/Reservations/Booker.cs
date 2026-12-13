namespace HospitalityOS.Modules.Reservations.Domain.Reservations;

/// <summary>
/// The person who booked, stored on the reservation (owner decision 2026-12-13: v0.1 "basic profile on reservation";
/// no Guests module yet). <b>Personal data</b>: never logged, never in events, never audited; erasure and retention
/// (task 6.3) must anonymise it. When the Guests module exists it creates a profile from <c>reservation-created</c> and
/// <c>BookerGuestId</c> links it.
/// </summary>
internal sealed record Booker(string FirstName, string LastName, string? Email, string? Phone, string Language, int VipLevel)
{
    public const int NameMaxLength = 100;
    public const int EmailMaxLength = 254;
    public const int PhoneMaxLength = 32;
    public const int LanguageMaxLength = 8;
    public const int MaxVipLevel = 3;

    public static Booker Create(string firstName, string lastName, string? email, string? phone, string language, int vipLevel)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(firstName);
        ArgumentException.ThrowIfNullOrWhiteSpace(lastName);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        if (vipLevel is < 0 or > MaxVipLevel || firstName.Trim().Length > NameMaxLength || lastName.Trim().Length > NameMaxLength)
        {
            throw new ArgumentException("Invalid booker.", nameof(firstName));
        }

        return new Booker(
            firstName.Trim(),
            lastName.Trim(),
            string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
            string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
            language.Trim().ToLowerInvariant(),
            vipLevel);
    }
}
