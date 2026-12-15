using Microsoft.Extensions.Logging;

namespace HospitalityOS.Simulation.DemoTemplate;

/// <summary>
/// Operational data of Harbor City Hotel through the real API on a virtual clock (task 2.9). No scripted picture: a fresh
/// hotel plays <see cref="HarborTemplate.HistoryDays"/> routine days (bookings from a fixed-seed generator, check-ins,
/// cleaning, night audits) and today's morning (check-outs, bookings, cleaning — arrivals still to come). Seeded on an
/// earlier day: the missing days are played; business date already today: nothing.
/// </summary>
public sealed class HarborTemplateSeeder(HotelOperations operations, ILogger<HarborTemplateSeeder> logger)
{
    public async Task<DemoSeedOutcome> RunAsync(CancellationToken cancellationToken)
    {
        var clock = operations.Api.Clock;
        var hotel = operations.Hotel;
        var today = hotel.LocalDate(clock.RealUtcNow);
        var historyStart = today.AddDays(-HarborTemplate.HistoryDays);
        var routine = new RoutineDays(operations, HarborTemplate.GuestNames, logger);
        try
        {
            // An unstored business day reads as the (virtual) local date: the history's first day means "never used".
            clock.StartAt(hotel.At(historyStart, new TimeOnly(7, 0)));
            var businessDate = await operations.BusinessDateAsync(cancellationToken);
            if (businessDate >= today)
            {
                return DemoSeedOutcome.UpToDate;
            }

            var fresh = businessDate == historyStart;
            clock.StartAt(hotel.At(businessDate, new TimeOnly(7, 0)));
            for (var day = businessDate; day < today; day = day.AddDays(1))
            {
                await routine.PlayAsync(day, cancellationToken);
            }

            if (fresh)
            {
                // Today's morning, compressed into the part of today already past (07:00–10:00 onto 00:01 … a minute
                // before now), so virtual time never runs ahead of real time and nothing lies in the future.
                var realNow = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.RealUtcNow, hotel.TimeZone).DateTime);
                var available = Math.Max(0, (realNow - new TimeOnly(0, 1)).TotalMinutes - 1);
                await routine.MorningAsync(
                    today,
                    cancellationToken,
                    planned => new TimeOnly(0, 1).AddMinutes(Math.Clamp((planned - new TimeOnly(7, 0)).TotalMinutes / 180, 0, 1) * available),
                    keyTag: "/seed-morning");
            }

            await operations.SettleAsync(cancellationToken);
            return fresh ? DemoSeedOutcome.Created : DemoSeedOutcome.RolledForward;
        }
        finally
        {
            clock.ResetToRealTime();
        }
    }
}
