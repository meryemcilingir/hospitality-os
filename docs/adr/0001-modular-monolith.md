# 0001. Modular monolith with vertical slices

- Status: Accepted
- Date: 2026-12-12

## Context
One developer, zero budget, a domain with strong-consistency needs (inventory, money) and many cooperating areas (front desk, housekeeping, F&B…). The project must demonstrate clean boundaries to reviewers and stay extractable if it ever needs to scale out.

## Decision
- One deployable ASP.NET Core host containing ~15 modules.
- Each module = implementation project (`internal` by default) + `Contracts` project (public API, DTOs, integration events).
- One PostgreSQL database, one schema and one `DbContext` per module.
- Inside modules: vertical slices (`Features/<UseCase>`); rich domain model only where invariants are complex.
- Boundaries enforced by architecture tests (NetArchTest).

## Consequences
- + Simple deployment, debugging, transactions and local development (`docker compose up`).
- + Boundaries are compiler- and test-enforced; modules can be extracted later because they already communicate via contracts/events.
- − Discipline is required to avoid shared-database shortcuts; mitigated by schema separation and tests.
- − Single process = single failure domain; acceptable for target scale.

## Alternatives considered
- **Microservices**: distributed transactions, infra cost, operational burden — unjustified for one developer and this scale.
- **Layered monolith (no modules)**: fast start, but boundaries erode and the portfolio loses its main architectural story.
- **Textbook Clean Architecture with 4 projects per module**: ~60 projects of ceremony; vertical slices give the same separation where it matters.
