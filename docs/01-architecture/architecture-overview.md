# Architecture Overview

## 1. Style

**Modular Monolith** (ADR-0001): one deployable ASP.NET Core host, many modules with hard boundaries, one PostgreSQL database with one schema per module.

Why not microservices: one developer, zero budget, and a domain whose hardest problems (inventory, money) need strong consistency. A modular monolith gives the same boundary discipline with none of the distributed-systems tax, and each module can be extracted later because it already communicates through contracts and events.

Inside a module: **Vertical Slice** organisation (one folder per use case). A rich domain model is used only where invariants are complex (Reservations, FrontDesk, Billing, Housekeeping); simple modules (menus, settings) use thin handlers over EF Core.

## 2. Big picture

```
                 ┌───────────────────────────── Angular (Nx) ─────────────────────────────┐
                 │  guest PWA      staff app (role shells)      landing (prerendered)     │
                 └──────────┬──────────────────────┬──────────────────────────────────────┘
                            │ HTTPS (REST/JSON)     │ WebSocket (SignalR)
┌───────────────────────────▼──────────────────────▼────────────────────────────────────────┐
│ HospitalityOS.Api (host)                                                                 │
│  Middleware: correlation → auth → tenant context → rate limit → idempotency → endpoints  │
│  Hubs: OperationsHub, GuestHub                                                           │
│ ┌──────────┐┌──────────┐┌──────────────┐┌──────────┐┌─────────┐┌─────────┐ … 15 modules  │
│ │ Platform ││ Identity ││ Reservations ││FrontDesk ││ Billing ││  ...    │               │
│ └────┬─────┘└────┬─────┘└──────┬───────┘└────┬─────┘└────┬────┘└────┬────┘               │
│      └───── Contracts (sync queries) ─────────┴── Integration events (outbox) ──┘         │
│ BuildingBlocks: dispatcher · outbox/inbox · tenant context · audit · idempotency · clock │
│ Background services: OutboxProcessor · Schedulers · DemoSandboxCleanup                   │
└───────────────────────────────────────────┬──────────────────────────────────────────────┘
                                            │ Npgsql (RLS: SET LOCAL app.tenant_id)
                              ┌─────────────▼─────────────┐
                              │ PostgreSQL                │
                              │ schema per module + RLS   │
                              └───────────────────────────┘
        External (adapters): AI provider · email · KBS / e-invoice / channel manager (mocked)
```

## 3. Module anatomy

Each module = two projects:

```
Modules/Reservations/
├── HospitalityOS.Modules.Reservations.Contracts/   ← the only thing other modules may reference
│   ├── IReservationsApi.cs                          (sync queries + whitelisted commands)
│   ├── Dtos/
│   └── IntegrationEvents/                           (ReservationCreated v1 …)
└── HospitalityOS.Modules.Reservations/
    ├── ReservationsModule.cs                        (DI registration, endpoint mapping)
    ├── Domain/                                      (aggregates, value objects, domain events)
    ├── Features/
    │   ├── CreateReservation/                       (Request, Validator, Handler, Endpoint)
    │   ├── SearchAvailability/
    │   └── …
    ├── Consumers/                                   (integration event handlers)
    ├── Infrastructure/                              (DbContext, EF configurations, migrations)
    └── Api/ReservationsApi.cs                       (implements IReservationsApi)
```

`internal` is the default visibility; only Contracts are `public`. Architecture tests enforce references.

## 4. Request lifecycle (command)

1. **Correlation**: read/create `X-Correlation-Id`, push to log scope and Activity.
2. **Authentication**: JWT (staff) or guest access token (guest).
3. **Tenant context**: resolved from token claims (`tid`, `pid`); never from the URL or body for authority.
4. **Rate limiting**: per user / per guest token / per IP for anonymous demo endpoints.
5. **Endpoint**: permission policy (`[RequirePermission("reservations.create")]` equivalent).
6. **Dispatcher pipeline** (own, minimal — ADR-0008): logging → validation → transaction (opens transaction, sets `app.tenant_id`) → idempotency (commands marked `IIdempotentCommand`) → handler.
   Built so far (task 0.4b): logging (log scope `Module`/`RequestName`, outcome + duration, never request content; one span per request on the `HospitalityOS.Dispatcher` activity source) and validation (all FluentValidation validators of the request; failure → `request.validation_failed` with camelCase field paths). Transaction since 0.6 (`AddPersistence()`, registered after `AddDispatcher()`, innermost): commands in a read-write unit of work committed only on success, queries in a read-only one; both set `app.tenant_id` and fail closed without a tenant (`multi-tenancy.md` §4). Idempotency since 0.9, **inside** the transaction (changed from the original order "idempotency → transaction"): the stored result commits or rolls back with the command's state change, and a transaction-scoped advisory lock detects a concurrent duplicate (`messaging-and-consistency.md` §6). Since 0.7 `ITenantlessRequest`s run in a unit of work without tenant (ADR-0013). Behaviours constrained to `ICommand<>`/`IQuery<>` apply to that kind only.
7. **Handler**: loads aggregate, enforces resource-based rules, mutates, raises domain events.
8. **SaveChanges interceptors**: audit entries (since 0.9: `[Audited]` entities, written after a successful save on the same transaction); domain events → integration events written to the module outbox, **same transaction**.
9. **Commit** → response (`Result` mapped to HTTP, see `conventions.md` §3).
10. **OutboxProcessor** (async): publishes to in-process consumers and SignalR notifier; inbox guarantees idempotency.

Queries skip the idempotency step and run in a read-only transaction (needed for `SET LOCAL`); they may use `AsNoTracking` projections or raw SQL (still under RLS).

## 5. Layers and rules (summary)

| Rule | Enforcement |
|---|---|
| Modules reference other modules only via `*.Contracts` | NetArchTest |
| Contracts contain no logic and no EF types | NetArchTest |
| No module references `Api` host | NetArchTest |
| Domain has no dependency on EF Core / ASP.NET | NetArchTest |
| Sync dependency graph is acyclic | NetArchTest + review |
| Every endpoint has a permission | Startup check + test |
| Every tenant-scoped entity has `TenantId` + RLS | Migration test |

**Current state (task 0.5):** `backend/tests/HospitalityOS.ArchitectureTests` enforces the NetArchTest rows above plus: only `<Module>Module` is public in a module project; Contracts do not depend on any module's internals; building blocks know no module; `HospitalityOS.BuildingBlocks` (abstractions) has no EF Core/ASP.NET Core dependency. "Contracts contain no logic" is enforced as "no EF Core, ASP.NET Core, Npgsql or BuildingBlocks.Infrastructure types"; logic in Contracts is left to review. Modules are discovered from the test output by name, and a test fails when a folder under `src/Modules` is not covered. Rules match exact type names, not namespace prefixes, because NetArchTest also matches string literals. Deliberate violating samples prove the boundary rule and the cycle detection can fail. Since 0.7 the API checks at startup that every endpoint declares a permission (or a pinned exemption), and an architecture test allows `ITenantlessRequest` only for the four sign-in requests (ADR-0013). Since 0.6 the RLS migration test (`HospitalityOS.TenantIsolationTests`) checks every table with a `tenant_id` column for enabled + forced RLS and a policy.

## 6. Cross-cutting building blocks

| Block | Responsibility |
|---|---|
| `Dispatcher` | Command/query/event dispatch with pipeline behaviours |
| `Result` | Typed success/failure for expected business outcomes |
| `TenantContext` | Current tenant/property/user; fails closed when absent |
| `IClock` / `IBusinessDateProvider` | Testable time; property business date |
| `Money` | Amount + currency, arithmetic guarded by currency |
| `Outbox` / `Inbox` | Reliable event publication and idempotent consumption |
| `Idempotency` | `Idempotency-Key` storage and replay |
| `Audit` | Who/what/when/before/after for privileged changes |
| `IFileStorage` | Tenant-prefixed file storage |
| `IRealtimeNotifier` | Push to SignalR groups from consumers |

## 7. Where the hard problems live

| Problem | Doc |
|---|---|
| Never double-sell a room | `data-and-persistence.md` §Concurrency, rules R1/R6 |
| Never leak data across hotels | `multi-tenancy.md` |
| Never lose or duplicate side effects | `messaging-and-consistency.md` |
| Never let AI do what the guest cannot | `ai-concierge.md` |
| Never let automations loop | `automation-engine.md` |
| Keep UIs correct over flaky networks | `realtime.md` |
