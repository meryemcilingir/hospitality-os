# Observability and Testing

## 1. Logging
- Serilog, structured JSON, enriched with `TenantId`, `PropertyId`, `UserId` (hashed for guests), `CorrelationId`, `Module`.
- No PII in logs: request bodies are not logged; destructuring policies mask known sensitive properties.
- Levels: `Information` for business milestones (check-in done), `Warning` for expected failures worth attention (concurrency retries exhausted), `Error` for bugs/infrastructure.

## 2. Tracing and metrics
- OpenTelemetry for ASP.NET Core, HttpClient, Npgsql, plus custom spans for dispatcher, outbox processing and AI calls.
- Custom metrics: `outbox_pending`, `outbox_failed`, `outbox_latency_ms`, `booking_conflict_retries`, `signalr_connections`, `ai_tokens_used`, `sandbox_active`.
- Dev UI: see open question Q8 (recommended: Aspire Dashboard container).
- Health checks: `/health/live`, `/health/ready` (DB, outbox lag threshold).

## 3. Test strategy

| Level | Tool | Scope | Runs |
|---|---|---|---|
| Unit | xUnit | Domain aggregates, value objects, condition evaluator, pricing, priority scoring | Every commit |
| Architecture | NetArchTest | Module references, layering, naming, visibility | Every commit |
| Integration | xUnit + Testcontainers (PostgreSQL) + `WebApplicationFactory` | Feature slices end-to-end through HTTP, RLS, constraints, outbox, inbox, idempotency | Every commit |
| Tenant isolation | Custom suite (integration) | Every endpoint × cross-tenant ids | Every commit |
| Concurrency | Integration with parallel tasks | R1, R6, task claiming, stock decrement, night audit double start | Every commit |
| Realtime | `HubConnection` clients in tests | Group isolation, resync | Every commit |
| Frontend unit | Jest or Vitest (Nx default) | Stores, pure logic, critical components | Every commit |
| E2E | Playwright | Key user flows across apps; demo presets | PR + nightly |
| Simulation | Simulator scenarios in CI | Cross-module flows under virtual time | Nightly |
| Load (optional) | k6 (free, OSS) | Availability search, booking contention | Before releases |

Principles:
- Prefer integration tests through HTTP for features; unit tests for complex domain logic.
- **No in-memory database provider** — RLS, `EXCLUDE` constraints and `SKIP LOCKED` only exist in PostgreSQL.
- Tests named after rule IDs where applicable (`R6_overlapping_assignment_rejected_by_database`).
- One Testcontainers PostgreSQL per test run, database per test class, Respawn-style reset (or transactions) for speed.

## 4. CI (GitHub Actions)

```
on: push / pull_request
jobs:
  backend:  restore → build (warnings as errors) → unit + architecture → integration (Testcontainers)
  frontend: nx affected -t lint test build
  e2e:      docker compose up → playwright (PR: smoke; nightly: full + simulation)
  security: dependency vulnerability scan
```
Badges in README: build, tests, tenant isolation (endpoint count), coverage (informational, no gate).

## 5. Quality gates
- Build warnings are errors (nullable enabled).
- Architecture and tenant isolation suites must pass; they are never skipped.
- Formatting: `dotnet format` and Prettier/ESLint checks in CI.
