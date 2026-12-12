namespace HospitalityOS.BuildingBlocks.Results;

/// <summary>
/// Category of an expected business failure. The API layer maps each category to one HTTP status code
/// (task 0.4b), so handlers never deal with HTTP.
/// </summary>
public enum ErrorType
{
    /// <summary>The request is malformed or violates input rules (e.g. negative night count).</summary>
    Validation,

    /// <summary>
    /// The caller could not be authenticated by this request (e.g. wrong password, invalid refresh token). Only the
    /// sign-in flow returns it; a missing or invalid access token is answered by the authentication middleware.
    /// </summary>
    Unauthorized,

    /// <summary>The caller lacks a resource-based right (e.g. reversal above their limit).</summary>
    Forbidden,

    /// <summary>The referenced resource does not exist for the current tenant.</summary>
    NotFound,

    /// <summary>The request conflicts with the current state (e.g. room already assigned, stale row version).</summary>
    Conflict,

    /// <summary>A well-formed request is refused by a business rule (e.g. no availability, folio closed).</summary>
    BusinessRule,
}
