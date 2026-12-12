# Platform Module

Status: In progress (tenant registry and RLS, task 0.6) · Schema: `platform` · Owner docs: `modules.md` row #1 · First release: v0.1

## 1. Purpose
Source of truth for tenants, the property registry, plans/limits, feature flags and the demo sandbox lifecycle (ADR-0006). It does **not** own users (Identity) or room structure (PropertySetup).

## 2. Aggregates and key entities
- **Tenant** (`Id: TenantId`, `Name` ≤ 200, `Status: Active|Suspended`, `IsDemo`, `CreatedAt`) — `Tenant.Create(name, isDemo, clock)`.
- **Property** (`Id: PropertyId`, `TenantId`, `Name` ≤ 200, `Status: Active|Inactive`, `CreatedAt`) — `Property.Create(tenantId, name, clock)`.

Plan, demo expiry and template source (`02-domain/entities.md`) are added with the features that use them (demo
sandboxes, task 2.9). `TenantId`/`PropertyId` are shared strongly typed ids in BuildingBlocks (`Tenancy/`), uuid v7 from
the injected clock.

## 3. Features (vertical slices)
| Feature | Type | Endpoint | Permission | Rules | Release | Status |
|---|---|---|---|---|---|---|

| Failed outbox messages | Platform admin (no dispatcher, `IOutboxAdministration` as `hos_platform`) | `GET /api/outbox-messages` | `platform.outbox.manage` | E3 | v0.1 | Done (0.8) |
| Replay a failed message | Platform admin | `POST /api/outbox-messages/{id}/replay` (204/404/409) | `platform.outbox.manage` | E3 | v0.1 | Done (0.8) |

Platform-wide endpoints work across tenants without a tenant context, so they are not dispatched commands (no tenant
unit of work); they call platform infrastructure services that use `hos_platform`. Task 2.9 adds the demo sandboxes.

## 4. Contracts exposed (`Platform.Contracts`)
- Queries: `IPropertyRegistry.IsActivePropertyAsync(PropertyId)` (task 0.7) — runs in the caller's unit of work and
  tenant context, so a property of another tenant is reported as absent. Used by Identity's permission resolution to
  reject a `pid` that is not an active property of the token's tenant.
- `ITenantDirectory.DescribeAsync(tenants, allPropertiesOf, properties)` (task 0.12a, ADR-0013 §9) — names of active
  tenants and properties for the property picker. Only inside the verified tenant-less sign-in unit of work (throws
  otherwise); implemented by the definer function `platform.directory_names` (migration `TenantDirectory`), which reads
  each requested tenant in that tenant's own RLS context and answers nothing unless `app.user_id` is set and
  `app.tenant_id` is not. `EXECUTE` for `hos_app` only.
- Commands (only for orchestrators / transactional exceptions): none yet.

Sync dependencies: None (bottom of the sync graph). Identity and PropertySetup depend on `Platform.Contracts`.

## 5. Events
- Published: none yet.
- Consumed: none yet.

## 6. Realtime
None yet.

## 7. Data
`PlatformDbContext` (internal, `ModuleDbContext`), schema `platform`, migrations in `Infrastructure/Migrations`
(history table `platform.__ef_migrations_history`). Owner of all objects: `hos_migrator` (ADR-0012).

| Table | Key columns | Tenant isolation |
|---|---|---|
| `platform.tenants` | `id` (PK), `name`, `status`, `is_demo`, `created_at` | Forced RLS on `id = app.tenant_id`; EF filter `Id == CurrentTenantId` |
| `platform.properties` | `id` (PK), `tenant_id` (FK → tenants, restrict), `name`, `status`, `created_at`; index `(tenant_id, id)` | Forced RLS on `tenant_id`; EF filter `TenantId == CurrentTenantId` |

Add a migration (from `backend/`, after `dotnet tool restore`):
`dotnet ef migrations add <Name> --project src/Modules/Platform/HospitalityOS.Modules.Platform --startup-project src/Modules/Platform/HospitalityOS.Modules.Platform --output-dir Infrastructure/Migrations`
(design-time factory, no database needed). Change the generated classes to `internal` and call
`EnableTenantRowLevelSecurity` for every new tenant-scoped table; the migration test fails otherwise.

## 8. Tests
- `tests/Modules/HospitalityOS.Modules.Platform.Tests` (Testcontainers): T1 query filters alone over a superuser
  connection (RLS bypassed on purpose, with a companion test proving the bypass), mapping round trip, enlisting in the
  unit of work, `SET LOCAL` through the EF interceptor outside the dispatcher (including single-row saves), fail closed
  without tenant context or transaction.
- `tests/HospitalityOS.TenantIsolationTests` covers the platform tables in the RLS, migration and role tests, and
  `platform.directory_names` (`TenantDirectoryFunctionTests`: only in the verified sign-in context, only requested active
  entries, no tenant left set; plus the catalog test of every definer function).
- Architecture tests (`HospitalityOS.ArchitectureTests`) cover the module automatically: no dependency on other modules' internals, only `PlatformModule` is public, Contracts free of EF Core/ASP.NET Core/infrastructure, acyclic sync graph.

## 9. Open issues / decisions
- Composition: `PlatformModule.AddPlatformModule()` registers handlers and validators of the module assembly; `PlatformModule.MapPlatformEndpoints()` maps its endpoints (REST resource routes, conventions.md §3; none yet).
