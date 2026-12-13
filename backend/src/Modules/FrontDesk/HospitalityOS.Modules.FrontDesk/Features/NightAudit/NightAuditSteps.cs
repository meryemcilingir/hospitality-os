using System.Globalization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;
using HospitalityOS.Modules.FrontDesk.Domain.NightAudit;
using HospitalityOS.Modules.FrontDesk.Domain.Stays;
using HospitalityOS.Modules.FrontDesk.Features.Common;
using HospitalityOS.Modules.FrontDesk.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.FrontDesk.Features.NightAudit;

// ---------- Step 1: StartNightAudit ----------

/// <summary>
/// F9 step 1: locks the business day (<c>Open → Auditing</c>, row version) and creates the run. A second start while the day
/// is being audited is refused (409); a business date ahead of the property's calendar date cannot be audited (F8, 422).
/// </summary>
internal sealed record StartNightAudit : ICommand<Result<Guid>>;

internal sealed class StartNightAuditHandler(FrontDeskDbContext db, ITenantContext tenant, BusinessDates businessDates, IPropertySetupApi setup, ICurrentUser user, IClock clock)
    : ICommandHandler<StartNightAudit, Result<Guid>>
{
    public async Task<Result<Guid>> HandleAsync(StartNightAudit request, CancellationToken cancellationToken)
    {
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var day = await businessDates.CurrentAsync(propertyId, cancellationToken);
        var settings = await setup.GetSettingsAsync(propertyId, cancellationToken);
        if (day is null || settings is null)
        {
            return FrontDeskErrors.PropertyNotConfigured;
        }

        if (!day.IsOpen)
        {
            return FrontDeskErrors.NightAuditRunning;
        }

        if (day.Date > settings.LocalDate(clock.UtcNow))
        {
            return FrontDeskErrors.NightAuditTooEarly;
        }

        day.StartAudit();
        var run = NightAuditRun.Start(tenant.RequireTenantId(), propertyId, day.Date, user.UserId, clock.UtcNow);
        db.NightAuditRuns.Add(run);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return FrontDeskErrors.NightAuditRunning; // a concurrent start locked the day first
        }

        return run.Id;
    }
}

// ---------- Steps 2–5: RunNightAuditStep ----------

/// <summary>
/// Runs one step of a run in its own transaction; a completed step is skipped (resumable, idempotent). Step 2 calls
/// Reservations' public no-show command (orchestrator, ADR-0016); steps 3–5 are FrontDesk's.
/// </summary>
internal sealed record RunNightAuditStep(Guid RunId, int Number) : ICommand<Result>;

internal sealed class RunNightAuditStepHandler(
    FrontDeskDbContext db,
    ITenantContext tenant,
    IReservationsApi reservations,
    IPropertySetupApi setup,
    IIntegrationEventPublisher publisher,
    IClock clock)
    : ICommandHandler<RunNightAuditStep, Result>
{
    public async Task<Result> HandleAsync(RunNightAuditStep request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var run = await db.NightAuditRuns.Include(candidate => candidate.Steps)
            .SingleOrDefaultAsync(candidate => candidate.Id == request.RunId && candidate.PropertyId == tenant.PropertyId, cancellationToken);
        if (run is null)
        {
            return FrontDeskErrors.NightAuditNotFound;
        }

        if (run.Step(request.Number).Status == NightAuditStepStatus.Completed)
        {
            return Result.Success();
        }

        run.Resume();
        var result = request.Number switch
        {
            2 => $"{await reservations.MarkNoShowsAsync(run.BusinessDate, cancellationToken)} no-shows",
            3 => await PostRoomChargesAsync(run, cancellationToken),
            4 => await SnapshotAsync(run, cancellationToken),
            5 => await AdvanceAsync(run, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(request), "Steps 2–5 run here; step 1 is the start."),
        };
        run.CompleteStep(request.Number, result, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>F9 step 3: <c>room-charge-due</c> once per in-house stay with a night on the business date.</summary>
    private async Task<string> PostRoomChargesAsync(NightAuditRun run, CancellationToken cancellationToken)
    {
        var date = run.BusinessDate;
        var stays = await db.Stays
            .Where(stay => stay.PropertyId == run.PropertyId && stay.Status == StayStatus.InHouse && stay.Arrival <= date && stay.ExpectedDeparture > date)
            .ToListAsync(cancellationToken);
        var emitted = (await db.RoomCharges.Where(marker => marker.BusinessDate == date).Select(marker => marker.StayId).ToListAsync(cancellationToken)).ToHashSet();
        var due = stays.Where(stay => !emitted.Contains(stay.Id)).ToList();
        var prices = await reservations.GetNightPricesAsync([.. due.Select(stay => stay.LineId)], date, cancellationToken);
        foreach (var stay in due)
        {
            if (!prices.TryGetValue(stay.LineId, out var price))
            {
                throw new InvalidOperationException($"The reservation line of stay {stay.Id} has no price for {date:O} (R3).");
            }

            db.RoomCharges.Add(RoomChargeMarker.Create(run.TenantId, run.PropertyId, stay.Id, date, run.Id, price.Amount, price.Currency));
            await publisher.PublishAsync(new RoomChargeDue(stay.Id, date, price.Amount, price.Currency, price.RatePlanCode), cancellationToken);
        }

        return string.Create(CultureInfo.InvariantCulture, $"{due.Count} room charges ({emitted.Count} already emitted)");
    }

    /// <summary>F9 step 4: the day's figures (recomputed and replaced when the step is re-run).</summary>
    private async Task<string> SnapshotAsync(NightAuditRun run, CancellationToken cancellationToken)
    {
        var date = run.BusinessDate;
        var charges = await db.RoomCharges.Where(marker => marker.BusinessDate == date && marker.PropertyId == run.PropertyId).ToListAsync(cancellationToken);
        var arrivals = await db.Stays.CountAsync(stay => stay.PropertyId == run.PropertyId && stay.Arrival == date, cancellationToken);
        var departures = await db.Stays.CountAsync(stay => stay.PropertyId == run.PropertyId && stay.DepartedOn == date, cancellationToken);
        var noShowResult = run.Step(2).Result ?? "0";
        var noShows = int.Parse(noShowResult.Split(' ')[0], CultureInfo.InvariantCulture);
        var currency = (await setup.GetSettingsAsync(run.PropertyId, cancellationToken))?.Currency ?? charges.FirstOrDefault()?.Currency ?? "EUR";

        var existing = await db.DailyFigures.SingleOrDefaultAsync(figures => figures.PropertyId == run.PropertyId && figures.BusinessDate == date, cancellationToken);
        if (existing is not null)
        {
            db.DailyFigures.Remove(existing);
            await db.SaveChangesAsync(cancellationToken);
        }

        var figures = Domain.NightAudit.DailyFigures.Capture(
            run.TenantId, run.PropertyId, date, charges.Count, arrivals, departures, noShows, charges.Count, charges.Sum(marker => marker.Amount), currency, clock.UtcNow);
        db.DailyFigures.Add(figures);
        return string.Create(CultureInfo.InvariantCulture, $"{figures.RoomsOccupied} occupied, revenue {figures.RoomRevenue:0.00} {currency}");
    }

    /// <summary>F8, F9 step 5: the business date moves one day forward; the day opens again.</summary>
    private async Task<string> AdvanceAsync(NightAuditRun run, CancellationToken cancellationToken)
    {
        var day = await db.BusinessDays.SingleAsync(candidate => candidate.PropertyId == run.PropertyId, cancellationToken);
        if (day.Date != run.BusinessDate)
        {
            return $"already at {day.Date:O}";
        }

        day.Advance();
        var figures = await db.DailyFigures.AsNoTracking().SingleAsync(candidate => candidate.PropertyId == run.PropertyId && candidate.BusinessDate == run.BusinessDate, cancellationToken);
        await publisher.PublishAsync(new BusinessDateAdvanced(run.BusinessDate, day.Date), cancellationToken);
        await publisher.PublishAsync(
            new NightAuditCompleted(run.Id, run.BusinessDate, figures.RoomsOccupied, figures.NoShows, figures.RoomCharges, figures.RoomRevenue, figures.Currency),
            cancellationToken);
        return $"business date {day.Date:O}";
    }
}

// ---------- FailNightAuditStep ----------

/// <summary>Records a step's failure (its own transaction, after the step's transaction rolled back).</summary>
internal sealed record FailNightAuditStep(Guid RunId, int Number, string Error) : ICommand<Result>;

internal sealed class FailNightAuditStepHandler(FrontDeskDbContext db, ITenantContext tenant) : ICommandHandler<FailNightAuditStep, Result>
{
    public async Task<Result> HandleAsync(FailNightAuditStep request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var run = await db.NightAuditRuns.Include(candidate => candidate.Steps)
            .SingleOrDefaultAsync(candidate => candidate.Id == request.RunId && candidate.PropertyId == tenant.PropertyId, cancellationToken);
        if (run is null)
        {
            return FrontDeskErrors.NightAuditNotFound;
        }

        run.Fail(request.Number, request.Error);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
