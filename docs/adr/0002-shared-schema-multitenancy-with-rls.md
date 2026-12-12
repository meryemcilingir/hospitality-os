# 0002. Shared-schema multi-tenancy with EF filters and PostgreSQL RLS

- Status: Accepted
- Date: 2026-12-12

## Context
Hotels must never see each other's data. The product must support many small tenants cheaply — including one temporary tenant per demo visitor — and chains with several properties.

## Decision
- Tenant → Property hierarchy; `TenantId` (+ `PropertyId`) on every scoped row.
- Shared database and schema.
- Two independent isolation layers: EF Core global query filters (application) and PostgreSQL Row-Level Security (database), with `SET LOCAL app.tenant_id` per transaction.
- Isolation extended to realtime groups, jobs, cache, files and exports.
- An automated cross-tenant test suite over every endpoint runs in CI.

Details: `docs/01-architecture/multi-tenancy.md`.

## Consequences
- + Tenants are cheap (one row); one migration path; demo sandboxes become trivial.
- + A bug in application filtering is caught by RLS (defence in depth).
- − Every DB access must run in a transaction so `SET LOCAL` applies; enforced by infrastructure.
- − Per-tenant restore is harder (mitigated with per-tenant export).
- − Noisy-neighbour risk at scale; acceptable for target scale.

## Alternatives considered
- **Database per tenant**: strongest isolation, but N migrations/pools and heavy ops.
- **Schema per tenant**: similar ops cost and EF model caching complexity.
- **App-level filtering only**: one missed filter leaks data; not acceptable for the core promise of the product.
