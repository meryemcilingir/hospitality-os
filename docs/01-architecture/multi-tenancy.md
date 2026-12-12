# Multi-Tenancy and Data Isolation

Decision: shared database, shared schema, `TenantId` discriminator, with defence in depth (ADR-0002).

## 1. Tenant model

```
Tenant (organisation, billing unit)
 └── Property (hotel)  1..N
      └── operational data (rooms, reservations, stays, tasks…)
```

- **Tenant ≠ hotel.** A tenant can own several properties (small chains). Deciding this now avoids the most expensive later migration.
- Organisation-level data (users, role templates, guest profiles shared across the chain) carries `TenantId` only.
- Property-level data carries `TenantId` **and** `PropertyId`.
- Guest profiles are tenant-level so a chain recognises returning guests across its hotels.

## 2. Why shared schema

| Option | Pros | Cons | Verdict |
|---|---|---|---|
| DB per tenant | Strongest isolation, easy per-tenant restore | Migrations × N, connection pools × N, ops burden | Too heavy for one developer |
| Schema per tenant | Good isolation | Same migration problem; EF model caching issues | Too heavy |
| **Shared schema + TenantId + RLS** | One migration path, cheap tenants (demo sandboxes!), efficient | Isolation depends on discipline → mitigated by RLS + tests | **Chosen** |

Cheap tenants matter: the public demo creates one tenant per visitor (ADR-0006).

## 3. Resolving the tenant

| Caller | Source of tenant/property | Notes |
|---|---|---|
| Staff | JWT claims `tid` + active `pid` (selected property) | Property switch issues a new token after checking assignments |
| Guest | Guest access token → Stay → Tenant/Property | Resolved server-side |
| Background job / outbox consumer | Message envelope `TenantId`/`PropertyId` | Restored into `TenantContext` before handling |
| Platform admin | No tenant by default; impersonation sets one explicitly, audited | v1.0 |
| Anonymous (landing, demo start) | None | May only hit platform endpoints |

Tenant ids in URLs/bodies are never trusted for authority; they are cross-checked against the context.

## 4. Isolation layers

| Layer | Mechanism | Rule |
|---|---|---|
| Application | EF Core global query filters on `TenantId` (+ `PropertyId` where applicable) | T1 |
| Database | PostgreSQL RLS policies using `current_setting('app.tenant_id')`; app role is not table owner, `FORCE ROW LEVEL SECURITY` | T2 |
| Connection | `SET LOCAL app.tenant_id = …` executed at transaction start by a DbConnection/transaction interceptor; queries outside a transaction are wrapped | T2 |
| Realtime | Group names built server-side from claims: `t:{tid}:p:{pid}:d:{dept}`, `t:{tid}:p:{pid}:stay:{id}` | T3 |
| Background jobs | Every job/message carries tenant; a missing tenant on a tenant-scoped job fails | T4 |
| Cache | Key prefix `t:{tid}:` mandatory via a cache wrapper; raw `IMemoryCache` not injected into modules | T5 |
| Files | Paths `tenants/{tid}/properties/{pid}/…` via `IFileStorage`; downloads through short-lived signed URLs | T5 |
| Exports/reports | Generated inside a tenant context; files stored under the tenant prefix | T5 |
| Logs/traces | `TenantId`, `PropertyId` on every log scope and span | — |
| Demo endpoints | Only on `IsDemo` tenants; absent from production configuration | T6 |

### Why `SET LOCAL` and not `SET`
Npgsql pools connections. `SET` would leak a tenant id to the next request that reuses the connection. `SET LOCAL` is scoped to the current transaction and disappears at commit/rollback. Therefore every tenant-scoped DB access runs inside a transaction (the dispatcher's transaction behaviour for commands; a read-only transaction wrapper for queries).

### RLS policy shape
```sql
ALTER TABLE reservations.reservations ENABLE ROW LEVEL SECURITY;
ALTER TABLE reservations.reservations FORCE ROW LEVEL SECURITY;
CREATE POLICY tenant_isolation ON reservations.reservations
  USING (tenant_id = current_setting('app.tenant_id', true)::uuid)
  WITH CHECK (tenant_id = current_setting('app.tenant_id', true)::uuid);
```
`current_setting(..., true)` returns NULL when unset → the predicate is false → zero rows (fail closed).

Platform-level jobs (sandbox cleanup, outbox polling across tenants) use a separate DB role with `BYPASSRLS`, used only by Platform infrastructure code. The outbox processor reads messages with this role but **handles** each message under the message's tenant context with the normal role.

## 5. Property-level authorization within a tenant

Tenant isolation answers "which organisation"; property scope answers "which hotel inside it".
- Role assignments are scoped to the organisation or to a specific property (see `security-and-authorization.md`).
- The active property is a claim; endpoints for property data require the caller to hold a role assignment covering that property.
- Global query filters include `PropertyId` for property-scoped entities; RLS enforces tenant only (property checks are an application concern because one user may legitimately switch property).

## 6. Indexing

- Every index on tenant-scoped tables starts with `tenant_id` (and `property_id` when relevant): `(tenant_id, property_id, date)`.
- Unique constraints include `tenant_id`: e.g. `UNIQUE (tenant_id, property_id, number)` for rooms.

## 7. Verification

- **Tenant isolation test suite** (CI, mandatory): seeds tenants A and B; enumerates all endpoints from the endpoint data source; calls each with A's credentials using B's resource ids; expects 404/403 and no B data in any response.
- **RLS test**: raw SQL as the app role without `app.tenant_id` returns zero rows for every tenant-scoped table.
- **Migration test**: every table with `tenant_id` has RLS enabled and forced.
- **Realtime test**: a client of tenant A never receives a message published for tenant B.
- **Cache/file tests**: wrappers reject keys/paths without tenant prefix.

## 8. Tenant lifecycle

| Operation | Release | Notes |
|---|---|---|
| Create tenant + first property + owner | v0.1 (seed), v1.0 (self-service onboarding) | |
| Demo sandbox clone/expire | v0.1 | ADR-0006 |
| Suspend tenant | v1.0 | Blocks logins, keeps data |
| Export tenant data | v1.0 | GDPR/portability |
| Delete tenant | v1.0 | Hard delete after retention period; audited |
