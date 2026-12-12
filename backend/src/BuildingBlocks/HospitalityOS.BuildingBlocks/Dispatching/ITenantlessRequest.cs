namespace HospitalityOS.BuildingBlocks.Dispatching;

/// <summary>
/// Marks a command or query that runs <b>without</b> a tenant context (ADR-0013). Its unit of work starts with neither
/// <c>app.tenant_id</c> nor <c>app.user_id</c>; once the handler has verified who the caller is, it may scope the
/// transaction to that user with <c>DbSession.ActAsUserAsync</c>, which lets row-level security show the user's own
/// memberships and role assignments across tenants, read-only.
/// </summary>
/// <remarks>
/// Reserved for the sign-in flow: login, session refresh, logout and property selection. An architecture test fails for
/// any other implementation, so a new tenant-less request needs an ADR first.
/// </remarks>
#pragma warning disable CA1040 // Marker interface: the dispatcher's transaction behaviour reads it.
public interface ITenantlessRequest;
#pragma warning restore CA1040
