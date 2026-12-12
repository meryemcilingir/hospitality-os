# PropertySetup Module

Status: In progress (skeleton, task 0.5) · Schema: `property` · Owner docs: `modules.md` row #3 · First release: v0.1

## 1. Purpose
Source of truth for property settings (timezone, currency, check-in/out times, policies), floors, room types, rooms, departments and outlets. It does **not** own room status (four dimensions, ADR-0005) or prices (Reservations).

## 2. Aggregates and key entities
None yet. See `02-domain/entities.md` for the planned model.

## 3. Features (vertical slices)
| Feature | Type | Endpoint | Permission | Rules | Release | Status |
|---|---|---|---|---|---|---|
| — | | | | | | |

Task 1.1 adds CRUD for settings, floors, room types and rooms, the "Aurora" seed template and `property.room-changed` events.

## 4. Contracts exposed (`PropertySetup.Contracts`)
- Queries: none yet.
- Commands (only for orchestrators / transactional exceptions): none yet.

Sync dependencies: `Platform.Contracts` (modules.md §3). Most business modules depend on `PropertySetup.Contracts`.

## 5. Events
- Published: none yet.
- Consumed: none yet.

## 6. Realtime
None yet.

## 7. Data
No tables yet; the `property` schema is created with the module's first DbContext.

## 8. Tests
- Architecture tests (`HospitalityOS.ArchitectureTests`) cover the module automatically: no dependency on other modules' internals, only `PropertySetupModule` is public, Contracts free of EF Core/ASP.NET Core/infrastructure, acyclic sync graph.

## 9. Open issues / decisions
- Composition: `PropertySetupModule.AddPropertySetupModule()` registers handlers and validators of the module assembly; `PropertySetupModule.MapPropertySetupEndpoints()` maps its endpoints (REST resource routes, conventions.md §3; none yet).
