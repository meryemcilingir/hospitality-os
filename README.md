# HospitalityOS (working name)

> Multi-tenant, event-driven hotel operations platform: front desk, housekeeping, maintenance, F&B and guests working off one live state — with a secure AI concierge and a no-code automation builder.

[![CI](https://github.com/meryemcilingir/hospitality-os/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/meryemcilingir/hospitality-os/actions/workflows/ci.yml)

<!-- More badges later in Phase 0: tests · tenant isolation endpoints (0.10) · licence -->

**Status:** planning complete, Phase 0 (Foundations) in progress. Source-available under FSL-1.1-ALv2.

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
Prerequisites: Docker (with Compose v2), .NET SDK 10.0.1xx (pinned in `backend/global.json`), Node.js 24+.

```bash
cp .env.example .env          # then replace every "change-me" with a random value
docker compose up -d --wait   # PostgreSQL, API (migrates at startup), Aspire Dashboard
curl http://localhost:8080/health/ready
```

| Service | URL |
|---|---|
| Staff app | http://localhost:4200 — run `./scripts/seed-dev.sh` once, then sign in as `reception@aurora.test` / `Aurora-Demo-2026!` (local seed) |
| API | http://localhost:8080 (`/health/live`, `/health/ready`) |
| Aspire Dashboard (logs, traces, metrics) | http://localhost:18888 — log in with `DASHBOARD_BROWSER_TOKEN` from `.env` |
| PostgreSQL | localhost:5432 — the API connects as `hos_app` (no superuser, row-level security enforced), migrations as `hos_migrator` ([ADR-0012](docs/adr/0012-database-roles-for-rls.md)) |

Database roles are created on the first start of an empty volume. If you ran the stack before task 0.6, recreate it once with `docker compose down -v` (deletes local data).

Build and test from source:

```bash
cd backend && dotnet build && dotnet test   # integration tests need Docker (Testcontainers)
cd frontend && npm ci && npx nx run-many -t lint test build
```

## Roadmap
See [`docs/05-delivery/release-scope.md`](docs/05-delivery/release-scope.md).

## Licence
[FSL-1.1-ALv2](LICENSE.md) — source-available; each version becomes Apache 2.0 two years after release. Not open source.
