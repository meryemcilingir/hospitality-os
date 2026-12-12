# HospitalityOS (working name)

> Multi-tenant, event-driven hotel operations platform: front desk, housekeeping, maintenance, F&B and guests working off one live state — with a secure AI concierge and a no-code automation builder.

**Status:** planning complete, Phase 0 (Foundations) starting. Source-available under FSL-1.1-ALv2.

<!-- Badges (Phase 0): build · tests · tenant isolation endpoints · licence -->

## Why this project
Small and boutique hotels coordinate departments through WhatsApp, paper and a legacy PMS. HospitalityOS gives every department the same real-time picture, catches service problems before they turn into bad reviews, and lets managers automate workflows safely.

## Highlights (planned per release)
- **Live Multi-Role Demo** — switch roles in one click and watch panels react in real time (v0.1)
- **Tenant Isolation Playground** — two hotels, provably unable to see each other (v0.1)
- **Hotel Day Simulator** — deterministic scenarios running real commands (v0.2)
- **Guest ↔ Staff translation** (v0.2)
- **Secure AI Concierge** — tool calling with confirmation, limits and idempotency (v0.3)
- **Guest Recovery Engine** (v0.3)
- **Automation Builder with dry-run** (v0.4)

## Tech stack
.NET 10 · ASP.NET Core · EF Core · PostgreSQL (RLS, exclusion constraints) · SignalR · Angular (signals, zoneless) · Nx · Docker Compose · xUnit · Testcontainers · Vitest · Playwright · OpenTelemetry

## Architecture
Modular monolith, vertical slices, transactional outbox/inbox, shared-schema multi-tenancy with row-level security. Start with [`docs/01-architecture/architecture-overview.md`](docs/01-architecture/architecture-overview.md) and the [ADRs](docs/adr/README.md).

## Run locally
Full stack via `docker compose up` is available after Phase 0 (task 0.2). Until then:

Prerequisites: .NET SDK 10.0.1xx (pinned in `backend/global.json`), Node.js 24+.

```bash
# Backend
cd backend
dotnet build

# Frontend (Nx workspace: staff, guest, landing + Playwright e2e)
cd frontend
npm ci
npx nx run-many -t build
npx nx run-many -t lint
npx nx run-many -t test
```

## Roadmap
See [`docs/05-delivery/release-scope.md`](docs/05-delivery/release-scope.md).

## Licence
[FSL-1.1-ALv2](LICENSE.md) — source-available; each version becomes Apache 2.0 two years after release. Not open source.
