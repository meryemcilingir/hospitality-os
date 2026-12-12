using HospitalityOS.BuildingBlocks.Results;

namespace HospitalityOS.Modules.Identity.Features.Common;

/// <summary>
/// The result of a sign-in step whose rejection must still be <b>committed</b>: a wrong password counts towards the
/// lockout, a reused refresh token revokes the session. The command therefore succeeds (the unit of work commits) and
/// carries the rejection, which the endpoint turns into the ProblemDetails response.
/// </summary>
internal sealed record SessionOutcome<T>(T? Value, Error? Rejection)
    where T : class
{
    public static SessionOutcome<T> Accepted(T value) => new(value ?? throw new ArgumentNullException(nameof(value)), null);

    public static SessionOutcome<T> Rejected(Error rejection) => new(null, rejection ?? throw new ArgumentNullException(nameof(rejection)));
}
