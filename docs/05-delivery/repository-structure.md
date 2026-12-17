# Repository Structure

Single repository (monorepo) for backend, frontend, deployment and docs.

```
hospitality-os/
├── CLAUDE.md
├── README.md
├── LICENSE.md                      FSL-1.1-ALv2 (official text, copied verbatim from fsl.software)
├── CHANGELOG.md
├── docker-compose.yml              postgres, api, staff, guest, observability UI, mailpit (v0.2)
├── docker-compose.override.yml     local dev tweaks (ports, volumes)
├── .env.example
├── .editorconfig
├── .github/
│   ├── workflows/                  ci.yml, e2e.yml, screenshots.yml, images.yml (multi-arch images → ghcr.io), nightly.yml
│   └── dependabot.yml
├── docs/                           see docs/README.md
├── deploy/
│   ├── api.Dockerfile              API image (also the one-shot `migrate` process); build stage on $BUILDPLATFORM
│   ├── web.Dockerfile              builds an Angular app (Nx) and serves it with unprivileged nginx (APP=staff)
│   ├── compose.production.yml      published images: postgres, migrator, api, web (deployment.md)
│   ├── .env.production.example     production settings template (copied to deploy/.env on the server)
│   ├── postgres/init/01-roles.sh   database roles hos_migrator/hos_app (ADR-0012); also used by Testcontainers
│   └── nginx/staff.conf            SPA + same-origin proxy of /api and /hubs (WebSocket) to the API
├── scripts/                        seed-dev.sh/.ps1 + seed/dev-seed.sql (local/E2E seed, 0.12a); later db reset, record-demo-media, release helpers
├── backend/
│   ├── HospitalityOS.slnx
│   ├── .config/dotnet-tools.json   local tools (dotnet-ef)
│   ├── .editorconfig               backend-only settings visible in the Docker build context (migrations = generated code)
│   ├── Directory.Build.props       common settings (nullable, analyzers, warnings as errors)
│   ├── Directory.Packages.props    central package management
│   ├── src/
│   │   ├── Host/
│   │   │   └── HospitalityOS.Api/                 composition root: Program.cs, middleware, hubs, module registration
│   │   ├── BuildingBlocks/
│   │   │   ├── HospitalityOS.BuildingBlocks/                  abstractions: Result, Money, IClock, dispatcher, events
│   │   │   └── HospitalityOS.BuildingBlocks.Infrastructure/   EF base, RLS interceptor, outbox/inbox, idempotency, audit, file storage
│   │   └── Modules/
│   │       ├── Platform/
│   │       │   ├── HospitalityOS.Modules.Platform/
│   │       │   └── HospitalityOS.Modules.Platform.Contracts/
│   │       ├── Identity/        (same pair)
│   │       ├── PropertySetup/
│   │       ├── Reservations/
│   │       ├── FrontDesk/
│   │       ├── Billing/
│   │       ├── Guests/
│   │       ├── Housekeeping/
│   │       ├── Maintenance/
│   │       ├── GuestServices/
│   │       ├── Dining/
│   │       ├── Concierge/
│   │       ├── Automation/
│   │       ├── Notifications/
│   │       ├── Insights/
│   │       └── Simulation/
│   └── tests/
│       ├── HospitalityOS.BuildingBlocks.Tests/      unit tests for Result, Money, IClock
│       ├── HospitalityOS.BuildingBlocks.IntegrationTests/  idempotency (E5) and audit against PostgreSQL, probe schema
│       ├── HospitalityOS.ArchitectureTests/         NetArchTest rules; references the host, discovers modules by name
│       ├── HospitalityOS.Testing/                   shared test helpers without infrastructure (FakeClock, …)
│       ├── HospitalityOS.Api.Tests/                 host level: API contract (OpenAPI snapshot for the generated client)
│       ├── HospitalityOS.IntegrationTests.Shared/   Testcontainers fixture, ApiFactory, test tokens/endpoints, tenant + user seeding (namespace HospitalityOS.IntegrationTests)
│       ├── HospitalityOS.TenantIsolationTests/      roles, forced RLS, migration test, unit of work, pool leakage, endpoint isolation suite (0.10)
│       └── Modules/
│           ├── HospitalityOS.Modules.Reservations.Tests/   unit + integration for the module
│           └── …
└── frontend/
    ├── nx.json, package.json, tsconfig.base.json
    ├── apps/
    │   ├── staff/  staff-e2e/
    │   ├── guest/  guest-e2e/
    │   ├── landing/
    │   └── admin/                (v1.0)
    └── libs/                     see docs/04-frontend/frontend-architecture.md §2
```

## Inside a module project

```
HospitalityOS.Modules.Reservations/
├── ReservationsModule.cs          AddReservationsModule(), MapReservationsEndpoints() — the only public type
├── Domain/
│   ├── Reservations/              Reservation (aggregate), ReservationLine, ReservationStatus, events
│   ├── Inventory/                 RoomTypeInventory, InventoryCalculator
│   └── Assignments/               RoomAssignment
├── Features/
│   ├── CreateReservation/
│   │   ├── CreateReservationCommand.cs
│   │   ├── CreateReservationValidator.cs
│   │   ├── CreateReservationHandler.cs
│   │   └── CreateReservationEndpoint.cs
│   ├── SearchAvailability/
│   └── …
├── Consumers/                     handlers for other modules' integration events
├── Api/ReservationsApi.cs         implementation of IReservationsApi (Contracts)
└── Infrastructure/
    ├── ReservationsDbContext.cs
    ├── Configurations/            EF entity configurations
    ├── Migrations/
    └── Seed/
```

```
HospitalityOS.Modules.Reservations.Contracts/
├── IReservationsApi.cs
├── Dtos/
└── IntegrationEvents/             ReservationCreated.cs (record, versioned)
```

## Why this layout
- **Two projects per module** is the smallest structure that lets the compiler enforce boundaries (`internal` + Contracts), avoiding the 4-projects-per-module ceremony of textbook Clean Architecture.
- **Feature folders** keep everything about a use case together, which is how changes actually happen.
- **Tests per module + cross-cutting suites** keep module tests fast and isolation/architecture guarantees global.
- **Central package management** keeps versions consistent across 30+ projects.
