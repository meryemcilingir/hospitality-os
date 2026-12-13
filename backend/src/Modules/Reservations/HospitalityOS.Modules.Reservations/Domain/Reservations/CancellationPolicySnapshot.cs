using HospitalityOS.Modules.Reservations.Domain.Rates;

namespace HospitalityOS.Modules.Reservations.Domain.Reservations;

/// <summary>The cancellation policy as it was at booking (R3): later policy changes never alter it (R4, F10 use this copy).</summary>
internal sealed record CancellationPolicySnapshot(string Code, string Name, int FreeUntilHoursBeforeArrival, PenaltyType PenaltyType, decimal PenaltyValue)
{
    public static CancellationPolicySnapshot Of(CancellationPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        return new(policy.Code, policy.Name, policy.FreeUntilHoursBeforeArrival, policy.PenaltyType, policy.PenaltyValue);
    }
}
