# Identity Module

Status: In progress (skeleton, task 0.5) · Schema: `identity` · Owner docs: `modules.md` row #2 · First release: v0.1

## 1. Purpose
Source of truth for users, memberships, roles, permissions, scoped role assignments, invitations, guest access tokens and token issuing. It does **not** own guest profile data (Guests).

## 2. Aggregates and key entities
None yet. See `02-domain/entities.md` for the planned model.

## 3. Features (vertical slices)
| Feature | Type | Endpoint | Permission | Rules | Release | Status |
|---|---|---|---|---|---|---|
| — | | | | | | |

Task 0.7 adds login, refresh rotation with reuse detection, logout, system role templates, scoped role assignments, the permission policy and the startup check that every endpoint declares a permission.

## 4. Contracts exposed (`Identity.Contracts`)
- Queries: none yet.
- Commands (only for orchestrators / transactional exceptions): none yet.

Sync dependencies: `Platform.Contracts` (modules.md §3). Notifications depends on `Identity.Contracts`.

## 5. Events
- Published: none yet.
- Consumed: none yet.

## 6. Realtime
None yet.

## 7. Data
No tables yet; the `identity` schema is created with the module's first DbContext.

## 8. Tests
- Architecture tests (`HospitalityOS.ArchitectureTests`) cover the module automatically: no dependency on other modules' internals, only `IdentityModule` is public, Contracts free of EF Core/ASP.NET Core/infrastructure, acyclic sync graph.

## 9. Open issues / decisions
- Composition: `IdentityModule.AddIdentityModule()` registers handlers and validators of the module assembly; `IdentityModule.MapIdentityEndpoints()` maps its endpoints (REST resource routes, conventions.md §3; none yet).
