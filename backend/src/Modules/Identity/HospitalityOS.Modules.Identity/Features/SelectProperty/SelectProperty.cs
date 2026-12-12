using FluentValidation;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.Identity.Features.Common;
using HospitalityOS.Modules.Identity.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Identity.Features.SelectProperty;

/// <summary>
/// Switches the current session to a tenant (organisation level) or to one of its properties and returns an access
/// token for it. Tenant-less (ADR-0013) because the target tenant may differ from the token's: the handler itself
/// checks an active membership and, for a property, a role assignment that covers it. That an organisation-scoped
/// user's property really belongs to the tenant is checked on every request, where the tenant context exists
/// (permission resolution, <c>IPropertyRegistry</c>).
/// </summary>
internal sealed record SelectProperty(Guid TenantId, Guid? PropertyId) : ICommand<Result<SessionResponse>>, ITenantlessRequest;

internal sealed class SelectPropertyValidator : AbstractValidator<SelectProperty>
{
    public SelectPropertyValidator()
    {
        RuleFor(request => request.TenantId).NotEmpty();
        RuleFor(request => request.PropertyId).NotEqual(Guid.Empty);
    }
}

internal sealed class SelectPropertyHandler(IdentityDbContext db, DbSession session, ICurrentUser currentUser, SessionIssuer issuer)
    : ICommandHandler<SelectProperty, Result<SessionResponse>>
{
    public async Task<Result<SessionResponse>> HandleAsync(SelectProperty request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (currentUser is not { UserId: { } userId, SessionId: { } sessionId })
        {
            return IdentityErrors.SessionInvalid;
        }

        var userSession = await db.Sessions.SingleOrDefaultAsync(
            candidate => candidate.Id == sessionId && candidate.UserId == userId,
            cancellationToken);
        var user = await db.Users.SingleOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken);
        if (userSession is not { IsActive: true } || user is not { IsActive: true })
        {
            return IdentityErrors.SessionInvalid;
        }

        // The access token proved the user; only now does RLS show their own memberships and assignments.
        await session.ActAsUserAsync(userId, cancellationToken);
        var access = await UserAccess.LoadAsync(db, userId, cancellationToken);

        var tenant = new TenantId(request.TenantId);
        var property = request.PropertyId is { } id ? new PropertyId(id) : (PropertyId?)null;
        if (!access.Allows(tenant, null))
        {
            return IdentityErrors.NotAMember;
        }

        if (!access.Allows(tenant, property))
        {
            return IdentityErrors.PropertyNotAssigned;
        }

        userSession.Select(tenant, property);
        var response = await issuer.DescribeAsync(user, userSession, access, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return response;
    }
}
