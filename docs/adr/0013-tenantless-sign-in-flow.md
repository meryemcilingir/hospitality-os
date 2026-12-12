# 0013. Tenant-less sign-in flow with user-owned rows under RLS

- Status: Accepted
- Date: 2026-12-12

## Context
Since task 0.6 every dispatched request needs a tenant context, and every tenant table has forced RLS on
`app.tenant_id` (ADR-0002, ADR-0012). Signing in cannot work that way:

- At login the tenant is not known yet — the user is. One person may be a member of several tenants (small chains,
  consultants), so users cannot belong to a tenant.
- Login must read the user's memberships and role assignments **in every tenant** to choose a starting context and
  to offer a property picker; property selection must check them for a tenant that may differ from the token's.
- Refresh and logout arrive with nothing but a cookie.

Weakening RLS for these paths (a `BYPASSRLS` role, a global "all tenants" setting, `IgnoreQueryFilters()`) would open
exactly the hole the isolation layers exist to close.

## Decision
1. **Marker `ITenantlessRequest`** (BuildingBlocks dispatcher). The transaction behaviour runs such a request in a unit
   of work **without** `app.tenant_id` — even if the caller's token carries a tenant — so every tenant table shows no
   row. Only four requests may implement it: `Login`, `RefreshSession`, `Logout`, `SelectProperty` (Identity). An
   architecture test fails for any other implementation; a new one needs a new ADR.
2. **Global identity tables**: `identity.users`, `identity.sessions` and `identity.refresh_tokens` have no `tenant_id`
   and no RLS; only the Identity module touches them (module boundaries + schema per module). Sessions remember the
   selected tenant/property in `selected_tenant_id`/`selected_property_id`: a selection, not ownership. A database
   test classifies every table as tenant-scoped or explicitly tenant-less, so a new global table is a reviewed change.
3. **User-owned tenant tables**: `identity.memberships` and `identity.role_assignments` keep `tenant_id`, forced RLS and
   `tenant_isolation`, plus a second permissive policy `own_rows_read` **for `SELECT` only**:
   `user_id = NULLIF(current_setting('app.user_id', true), '')::uuid`. Reads therefore see
   `tenant_id = app.tenant_id OR user_id = app.user_id`; writes need the tenant, so a tenant-less caller can neither
   insert, update nor delete its own memberships (refinement of the owner's "tenant OR user" design, keeping writes
   tenant-only). EF Core query filters mirror the read rule (T1).
4. **`app.user_id` is set only after verification**: `DbSession.ActAsUserAsync(userId)` is allowed once per tenant-less
   unit of work, after the handler verified the password (login), the refresh token (refresh) or the access token and
   its live session (property selection). Tenant units of work never set it, so a normal request sees only its tenant.
5. **Tokens**: JWT access tokens (HS256, 15 min) with `sub`, `sid`, `tid`, `pid`, and `platform` for platform admins;
   permissions are resolved per request, never embedded. Refresh tokens are 256-bit random values in an httpOnly,
   Secure, SameSite=Strict cookie scoped to `/api/sessions/current`, stored as SHA-256 hashes, single-use; consuming
   one is an atomic conditional update, and presenting a consumed token revokes the whole session (reuse detection).
6. **Rejections that must persist** (failed-login counter, session revoked by reuse) are returned as a successful
   command whose outcome carries the rejection; the endpoint maps it to 401/403. The unit of work commits only
   successful results, so a plain failure would roll the counter or the revocation back.
7. **ASP.NET Core Identity**: the PBKDF2 `PasswordHasher` and Identity's default lockout (5 attempts, 5 minutes) are
   used; `UserManager` and the EF Core Identity stores are not — their `AspNet*` tables and global roles do not fit
   memberships, scoped role assignments and the module schema.
8. **Property selection trusts role assignments; requests check the property**: `SelectProperty` requires an active
   membership and, for a property, a covering assignment. Whether an organisation-scoped user's `pid` really is an
   active property of the tenant is checked on every request by the permission resolution, inside the tenant context
   (`Platform.Contracts.IPropertyRegistry`); a foreign `pid` grants nothing.
9. **Names for the property picker (amendment, task 0.12a, owner 2026-12-12)**: every session response carries
   `tenants: [{ id, name, properties: [{ id, name }] }]` — the active tenants of the user's active memberships with
   their selectable active properties (all of them for an organisation-level role, else those of the property-level
   roles). Identity asks `Platform.Contracts.ITenantDirectory`, which calls the migration-owned function
   `platform.directory_names(tenant_ids, all_properties_of, property_ids)` (`SECURITY DEFINER`, fixed `search_path`,
   `EXECUTE` for `hos_app` only). The function answers only in the verified sign-in unit of work (`app.user_id` set,
   `app.tenant_id` not set), reads each requested tenant **inside that tenant's own context** (it sets `app.tenant_id`
   per loop step and resets it), so forced RLS and `tenant_isolation` stay the only rule — no extra policy, also not
   for the owner role — and returns ids and names of active entries only. The C# side refuses calls outside that unit
   of work, and Identity passes only ids from the user's own rows.

## Consequences
- + RLS stays the second, independent layer during sign-in: a bug in a login handler can at most read the verified
  user's own memberships, never another user's, and cannot change them.
- + The exemption is small and visible: four request types, three global tables, one read policy, all pinned by tests.
- + Users are global, so multi-tenant staff and later SSO need no data migration.
- − Two session variables instead of one; `own_rows_read` trusts `app.user_id`, so only `DbSession.ActAsUserAsync`
  may set it (tested; RLS cannot know whether the code verified the user).
- − The permission check opens one extra read-only unit of work per request (no cache yet; a role change takes effect
  with the next request).
- − Rejections with side effects use an outcome type instead of a failed `Result`.
- − (§9) A second definer function next to ADR-0014's; covered by the catalog test of every `SECURITY DEFINER`
  function and by tests that it answers nothing outside the verified sign-in unit of work and leaves no tenant set.

## Alternatives considered
- **`BYPASSRLS` role or a "platform" session for login**: login code could read every tenant's memberships; one bug
  away from a cross-tenant leak.
- **Users as tenant-scoped rows (one user per tenant)**: duplicated logins and passwords for chain staff; no shared
  identity for SSO later.
- **Membership lookup through a `SECURITY DEFINER` function**: hides the access rule in SQL, harder to test and to
  read than an explicit policy.
- **Policy `tenant OR user` for all commands**: lets a tenant-less caller delete or re-point its own memberships.
- **Tenant id as a login form field**: worse UX, and still needs a cross-tenant check for property switching.
- **Full ASP.NET Core Identity with EF stores**: brings `AspNetRoles`/claims tables that duplicate and contradict
  scoped role assignments.
