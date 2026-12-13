using FluentValidation;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Reservations.Contracts;
using HospitalityOS.Modules.Reservations.Domain.Rates;
using HospitalityOS.Modules.Reservations.Features.Common;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Reservations.Features.Rates;

internal sealed record RatePlanResponse(
    Guid Id,
    string Code,
    string Name,
    MealPlan MealPlan,
    Guid CancellationPolicyId,
    bool IsDerived,
    Guid? ParentRatePlanId,
    RateDerivation? Derivation,
    decimal? PercentOff,
    bool IsActive)
{
    public static RatePlanResponse From(RatePlan plan) => new(
        plan.Id.Value,
        plan.Code,
        plan.Name,
        plan.MealPlan,
        plan.CancellationPolicyId,
        plan.IsDerived,
        plan.ParentRatePlanId?.Value,
        plan.Derivation,
        plan.DerivationValue,
        plan.IsActive);
}

internal static class RatePlanRules
{
    public static void Fields<T>(AbstractValidator<T> validator, Func<T, string> code, Func<T, string> name, Func<T, MealPlan> mealPlan, Func<T, Guid> policy)
    {
        validator.RuleFor(request => code(request)).NotEmpty().Matches("^[A-Za-z0-9]{2,10}$").WithMessage("2–10 letters or digits.").OverridePropertyName("code");
        validator.RuleFor(request => name(request)).NotEmpty().MaximumLength(RatePlan.NameMaxLength).OverridePropertyName("name");
        validator.RuleFor(request => mealPlan(request)).IsInEnum().OverridePropertyName("mealPlan");
        validator.RuleFor(request => policy(request)).NotEmpty().OverridePropertyName("cancellationPolicyId");
    }
}

internal sealed record ListRatePlans : IQuery<Result<IReadOnlyList<RatePlanResponse>>>;

internal sealed class ListRatePlansHandler(ReservationsDbContext db, ITenantContext tenant) : IQueryHandler<ListRatePlans, Result<IReadOnlyList<RatePlanResponse>>>
{
    public async Task<Result<IReadOnlyList<RatePlanResponse>>> HandleAsync(ListRatePlans request, CancellationToken cancellationToken)
    {
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var plans = await db.RatePlans.AsNoTracking()
            .Where(plan => plan.PropertyId == propertyId)
            .OrderBy(plan => plan.IsDerived)
            .ThenBy(plan => plan.Code)
            .ToListAsync(cancellationToken);
        return plans.Select(RatePlanResponse.From).ToList();
    }
}

/// <summary>
/// Creates the base plan (BAR, <c>percentOff</c> null — one per property) or a plan derived from it
/// (<c>percentOff</c> 0 &lt; p &lt; 100).
/// </summary>
internal sealed record CreateRatePlan(string Code, string Name, MealPlan MealPlan, Guid CancellationPolicyId, decimal? PercentOff)
    : ICommand<Result<RatePlanResponse>>;

internal sealed class CreateRatePlanValidator : AbstractValidator<CreateRatePlan>
{
    public CreateRatePlanValidator()
    {
        RatePlanRules.Fields(this, request => request.Code, request => request.Name, request => request.MealPlan, request => request.CancellationPolicyId);
        RuleFor(request => request.PercentOff)
            .Must(value => value is null || RatePlan.IsValidPercentOff(value))
            .WithMessage("Percent off is 0 < value < 100 with at most two decimals, or null for the base plan.");
    }
}

internal sealed class CreateRatePlanHandler(ReservationsDbContext db, ITenantContext tenant, IClock clock) : ICommandHandler<CreateRatePlan, Result<RatePlanResponse>>
{
    public async Task<Result<RatePlanResponse>> HandleAsync(CreateRatePlan request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        if (!await db.CancellationPolicies.AnyAsync(policy => policy.Id == request.CancellationPolicyId && policy.PropertyId == propertyId, cancellationToken))
        {
            return ReservationsErrors.CancellationPolicyNotFound;
        }

        var code = RatePlan.NormalizeCode(request.Code);
        if (await db.RatePlans.AnyAsync(plan => plan.PropertyId == propertyId && plan.Code == code, cancellationToken))
        {
            return ReservationsErrors.RatePlanCodeTaken;
        }

        var basePlan = await db.RatePlans.SingleOrDefaultAsync(plan => plan.PropertyId == propertyId && !plan.IsDerived, cancellationToken);
        RatePlan created;
        if (request.PercentOff is not { } percentOff)
        {
            if (basePlan is not null)
            {
                return ReservationsErrors.BaseRatePlanExists;
            }

            created = RatePlan.CreateBase(tenant.RequireTenantId(), propertyId, code, request.Name, request.MealPlan, request.CancellationPolicyId, clock);
        }
        else
        {
            if (basePlan is null)
            {
                return ReservationsErrors.BaseRatePlanMissing;
            }

            created = RatePlan.CreateDerived(
                tenant.RequireTenantId(), propertyId, basePlan, code, request.Name, request.MealPlan, request.CancellationPolicyId, percentOff, clock);
        }

        db.RatePlans.Add(created);
        await db.SaveChangesAsync(cancellationToken);
        return RatePlanResponse.From(created);
    }
}

/// <summary>Body of <c>PUT /api/rate-plans/{id}</c>; <c>percentOff</c> applies to derived plans only.</summary>
internal sealed record RatePlanBody(string Code, string Name, MealPlan MealPlan, Guid CancellationPolicyId, decimal? PercentOff, bool IsActive);

/// <summary>Changes a plan for future bookings; existing reservations keep their price snapshot (R3).</summary>
internal sealed record UpdateRatePlan(RatePlanId Id, string Code, string Name, MealPlan MealPlan, Guid CancellationPolicyId, decimal? PercentOff, bool IsActive)
    : ICommand<Result<RatePlanResponse>>;

internal sealed class UpdateRatePlanValidator : AbstractValidator<UpdateRatePlan>
{
    public UpdateRatePlanValidator()
    {
        RatePlanRules.Fields(this, request => request.Code, request => request.Name, request => request.MealPlan, request => request.CancellationPolicyId);
        RuleFor(request => request.PercentOff)
            .Must(value => value is null || RatePlan.IsValidPercentOff(value))
            .WithMessage("Percent off is 0 < value < 100 with at most two decimals.");
    }
}

internal sealed class UpdateRatePlanHandler(ReservationsDbContext db, ITenantContext tenant, IClock clock) : ICommandHandler<UpdateRatePlan, Result<RatePlanResponse>>
{
    public async Task<Result<RatePlanResponse>> HandleAsync(UpdateRatePlan request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var plan = await db.RatePlans.SingleOrDefaultAsync(candidate => candidate.Id == request.Id && candidate.PropertyId == propertyId, cancellationToken);
        if (plan is null)
        {
            return ReservationsErrors.RatePlanNotFound;
        }

        if (plan.IsDerived && request.PercentOff is null)
        {
            return Error.Validation(
                "request.validation_failed",
                "One or more fields are invalid.",
                [KeyValuePair.Create("percentOff", (IEnumerable<string>)["A derived plan needs its percent off."])]);
        }

        if (!await db.CancellationPolicies.AnyAsync(policy => policy.Id == request.CancellationPolicyId && policy.PropertyId == propertyId, cancellationToken))
        {
            return ReservationsErrors.CancellationPolicyNotFound;
        }

        var code = RatePlan.NormalizeCode(request.Code);
        if (await db.RatePlans.AnyAsync(other => other.PropertyId == propertyId && other.Code == code && other.Id != plan.Id, cancellationToken))
        {
            return ReservationsErrors.RatePlanCodeTaken;
        }

        plan.Update(code, request.Name, request.MealPlan, request.CancellationPolicyId, request.PercentOff, request.IsActive, clock);
        await db.SaveChangesAsync(cancellationToken);
        return RatePlanResponse.From(plan);
    }
}

internal static class RatePlanEndpoints
{
    /// <summary><c>/api/rate-plans</c>: list, create, update (rates.manage).</summary>
    public static void Map(IEndpointRouteBuilder plans)
    {
        plans.MapGet(
                string.Empty,
                async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new ListRatePlans(), cancellationToken)).ToHttpResult())
            .WithName("ListRatePlans")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.Rates.Manage);

        plans.MapPost(
                string.Empty,
                async (CreateRatePlan request, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(request, cancellationToken)).ToCreated("/api/rate-plans", plan => plan.Id))
            .WithName("CreateRatePlan")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequirePermission(Permissions.Rates.Manage);

        plans.MapPut(
                "/{id:guid}",
                async (Guid id, RatePlanBody body, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(
                        new UpdateRatePlan(new RatePlanId(id), body.Code, body.Name, body.MealPlan, body.CancellationPolicyId, body.PercentOff, body.IsActive),
                        cancellationToken)).ToHttpResult())
            .WithName("UpdateRatePlan")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequirePermission(Permissions.Rates.Manage);
    }
}
