using FluentValidation;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Reservations.Domain.Rates;
using HospitalityOS.Modules.Reservations.Features.Common;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Reservations.Features.Rates;

internal sealed record CancellationPolicyResponse(Guid Id, string Code, string Name, int FreeUntilHoursBeforeArrival, PenaltyType PenaltyType, decimal PenaltyValue)
{
    public static CancellationPolicyResponse From(CancellationPolicy policy) =>
        new(policy.Id, policy.Code, policy.Name, policy.FreeUntilHoursBeforeArrival, policy.PenaltyType, policy.PenaltyValue);
}

/// <summary>Cancellation policy fields, for create and update.</summary>
internal interface ICancellationPolicyFields
{
    string Code { get; }

    string Name { get; }

    int FreeUntilHoursBeforeArrival { get; }

    PenaltyType PenaltyType { get; }

    /// <summary>Percent (0–100] for <c>Percent</c>, amount in the property currency for <c>Fixed</c>, 0 for <c>FirstNight</c>.</summary>
    decimal PenaltyValue { get; }
}

/// <summary>Body of <c>PUT /api/cancellation-policies/{id}</c>.</summary>
internal sealed record CancellationPolicyBody(string Code, string Name, int FreeUntilHoursBeforeArrival, PenaltyType PenaltyType, decimal PenaltyValue)
    : ICancellationPolicyFields;

internal sealed class CancellationPolicyFieldsValidator : AbstractValidator<ICancellationPolicyFields>
{
    public CancellationPolicyFieldsValidator()
    {
        RuleFor(fields => fields.Code).NotEmpty().Matches("^[A-Za-z0-9]{2,10}$").WithMessage("2–10 letters or digits.");
        RuleFor(fields => fields.Name).NotEmpty().MaximumLength(CancellationPolicy.NameMaxLength);
        RuleFor(fields => fields.FreeUntilHoursBeforeArrival).InclusiveBetween(0, CancellationPolicy.MaxFreeHours);
        RuleFor(fields => fields.PenaltyType).IsInEnum();
        RuleFor(fields => fields.PenaltyValue)
            .Must((fields, value) => CancellationPolicy.IsValidPenalty(fields.PenaltyType, value))
            .WithMessage("FirstNight takes 0, Percent 0 < value ≤ 100 (two decimals), Fixed an amount > 0 (four decimals).");
    }
}

internal static class CancellationPolicyFields
{
    public static CancellationPolicyValues ToValues(this ICancellationPolicyFields fields) =>
        new(fields.Code, fields.Name, fields.FreeUntilHoursBeforeArrival, fields.PenaltyType, fields.PenaltyValue);
}

internal sealed record ListCancellationPolicies : IQuery<Result<IReadOnlyList<CancellationPolicyResponse>>>;

internal sealed class ListCancellationPoliciesHandler(ReservationsDbContext db, ITenantContext tenant)
    : IQueryHandler<ListCancellationPolicies, Result<IReadOnlyList<CancellationPolicyResponse>>>
{
    public async Task<Result<IReadOnlyList<CancellationPolicyResponse>>> HandleAsync(ListCancellationPolicies request, CancellationToken cancellationToken)
    {
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var policies = await db.CancellationPolicies.AsNoTracking()
            .Where(policy => policy.PropertyId == propertyId)
            .OrderBy(policy => policy.Code)
            .ToListAsync(cancellationToken);
        return policies.Select(CancellationPolicyResponse.From).ToList();
    }
}

internal sealed record CreateCancellationPolicy(string Code, string Name, int FreeUntilHoursBeforeArrival, PenaltyType PenaltyType, decimal PenaltyValue)
    : ICommand<Result<CancellationPolicyResponse>>, ICancellationPolicyFields;

internal sealed class CreateCancellationPolicyValidator : AbstractValidator<CreateCancellationPolicy>
{
    public CreateCancellationPolicyValidator() => Include(new CancellationPolicyFieldsValidator());
}

internal sealed class CreateCancellationPolicyHandler(ReservationsDbContext db, ITenantContext tenant, IClock clock)
    : ICommandHandler<CreateCancellationPolicy, Result<CancellationPolicyResponse>>
{
    public async Task<Result<CancellationPolicyResponse>> HandleAsync(CreateCancellationPolicy request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var code = CancellationPolicy.NormalizeCode(request.Code);
        if (await db.CancellationPolicies.AnyAsync(policy => policy.PropertyId == propertyId && policy.Code == code, cancellationToken))
        {
            return ReservationsErrors.CancellationPolicyCodeTaken;
        }

        var policy = CancellationPolicy.Create(tenant.RequireTenantId(), propertyId, request.ToValues(), clock);
        db.CancellationPolicies.Add(policy);
        await db.SaveChangesAsync(cancellationToken);
        return CancellationPolicyResponse.From(policy);
    }
}

/// <summary>Changes a policy for future bookings; existing reservations keep their snapshot (R3).</summary>
internal sealed record UpdateCancellationPolicy(Guid Id, string Code, string Name, int FreeUntilHoursBeforeArrival, PenaltyType PenaltyType, decimal PenaltyValue)
    : ICommand<Result<CancellationPolicyResponse>>, ICancellationPolicyFields;

internal sealed class UpdateCancellationPolicyValidator : AbstractValidator<UpdateCancellationPolicy>
{
    public UpdateCancellationPolicyValidator() => Include(new CancellationPolicyFieldsValidator());
}

internal sealed class UpdateCancellationPolicyHandler(ReservationsDbContext db, ITenantContext tenant, IClock clock)
    : ICommandHandler<UpdateCancellationPolicy, Result<CancellationPolicyResponse>>
{
    public async Task<Result<CancellationPolicyResponse>> HandleAsync(UpdateCancellationPolicy request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var policy = await db.CancellationPolicies.SingleOrDefaultAsync(candidate => candidate.Id == request.Id && candidate.PropertyId == propertyId, cancellationToken);
        if (policy is null)
        {
            return ReservationsErrors.CancellationPolicyNotFound;
        }

        var code = CancellationPolicy.NormalizeCode(request.Code);
        if (await db.CancellationPolicies.AnyAsync(other => other.PropertyId == propertyId && other.Code == code && other.Id != policy.Id, cancellationToken))
        {
            return ReservationsErrors.CancellationPolicyCodeTaken;
        }

        policy.Update(request.ToValues(), clock);
        await db.SaveChangesAsync(cancellationToken);
        return CancellationPolicyResponse.From(policy);
    }
}

internal static class CancellationPolicyEndpoints
{
    /// <summary><c>/api/cancellation-policies</c>: list, create, update (rates.manage).</summary>
    public static void Map(IEndpointRouteBuilder policies)
    {
        policies.MapGet(
                string.Empty,
                async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new ListCancellationPolicies(), cancellationToken)).ToHttpResult())
            .WithName("ListCancellationPolicies")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.Rates.Manage);

        policies.MapPost(
                string.Empty,
                async (CreateCancellationPolicy request, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(request, cancellationToken)).ToCreated("/api/cancellation-policies", policy => policy.Id))
            .WithName("CreateCancellationPolicy")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequirePermission(Permissions.Rates.Manage);

        policies.MapPut(
                "/{id:guid}",
                async (Guid id, CancellationPolicyBody body, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.SendAsync(
                        new UpdateCancellationPolicy(id, body.Code, body.Name, body.FreeUntilHoursBeforeArrival, body.PenaltyType, body.PenaltyValue),
                        cancellationToken)).ToHttpResult())
            .WithName("UpdateCancellationPolicy")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequirePermission(Permissions.Rates.Manage);
    }
}
