# Platform Module

Status: In progress (skeleton, task 0.5) · Schema: `platform` · Owner docs: `modules.md` row #1 · First release: v0.1

## 1. Purpose
Source of truth for tenants, the property registry, plans/limits, feature flags and the demo sandbox lifecycle (ADR-0006). It does **not** own users (Identity) or room structure (PropertySetup).

## 2. Aggregates and key entities
None yet. See `02-domain/entities.md` for the planned model.

## 3. Features (vertical slices)
| Feature | Type | Endpoint | Permission | Rules | Release | Status |
|---|---|---|---|---|---|---|
| — | | | | | | |

Task 0.6 (tenant context + RLS) adds the tenant registry and the `platform` schema; task 0.8 adds the outbox replay endpoint (`platform.outbox.manage`); task 2.9 the demo sandboxes.

## 4. Contracts exposed (`Platform.Contracts`)
- Queries: none yet.
- Commands (only for orchestrators / transactional exceptions): none yet.

Sync dependencies: None (bottom of the sync graph). Identity and PropertySetup depend on `Platform.Contracts`.

## 5. Events
- Published: none yet.
- Consumed: none yet.

## 6. Realtime
None yet.

## 7. Data
No tables yet; the `platform` schema is created with the module's first DbContext.

## 8. Tests
- Architecture tests (`HospitalityOS.ArchitectureTests`) cover the module automatically: no dependency on other modules' internals, only `PlatformModule` is public, Contracts free of EF Core/ASP.NET Core/infrastructure, acyclic sync graph.

## 9. Open issues / decisions
- Composition: `PlatformModule.AddPlatformModule()` registers handlers and validators of the module assembly; `PlatformModule.MapPlatformEndpoints()` maps its endpoints (REST resource routes, conventions.md §3; none yet).
