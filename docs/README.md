# Documentation

How the documentation is organised and how to keep it alive.

## Structure

```
docs/
├── 00-overview/        What and why: product spec, glossary, open questions
├── 01-architecture/    How the system is built: cross-cutting technical design
├── 02-domain/          The hotel domain: entities, rules, events (source of truth for behaviour)
├── 03-modules/         One working doc per module, created when the module is started
├── 04-frontend/        Angular apps, pages and user flows
├── 05-delivery/        Releases, roadmap, repository layout, conventions, Definition of Done
└── adr/                Architecture Decision Records (immutable history of decisions)
```

## Principles

1. **Docs are part of the change.** A pull request that changes behaviour updates the relevant doc in the same commit.
2. **One source of truth per topic.** Rules live in `02-domain/business-rules.md` (with IDs); other docs link to rule IDs instead of repeating them.
3. **ADRs are immutable.** A changed decision gets a new ADR that supersedes the old one; the old one is marked `Superseded by ADR-XXXX`.
4. **Write for the interview.** Every non-obvious choice has a "why" — an ADR or a short rationale paragraph.
5. **Short beats complete.** If a doc grows beyond ~400 lines, split it.

## Files

| Path | Purpose |
|---|---|
| `00-overview/product-spec.md` | Vision, users, value, principles, non-goals, NFRs, signature features |
| `00-overview/glossary.md` | Hotel and project terminology |
| `00-overview/open-questions.md` | Decisions not yet taken, with recommendations |
| `01-architecture/architecture-overview.md` | Big picture, layering, module anatomy, request lifecycle |
| `01-architecture/modules.md` | Module list, ownership, dependencies, main flows |
| `01-architecture/multi-tenancy.md` | Tenant model and isolation in every layer |
| `01-architecture/security-and-authorization.md` | AuthN, AuthZ, roles, permission matrix, guest access |
| `01-architecture/messaging-and-consistency.md` | Outbox/inbox, consistency model, transactional exceptions |
| `01-architecture/data-and-persistence.md` | Schemas, conventions, money, time, concurrency, migrations |
| `01-architecture/realtime.md` | SignalR hubs, groups, resync protocol |
| `01-architecture/ai-concierge.md` | Providers, tools, confirmation, limits, safety |
| `01-architecture/automation-engine.md` | DSL, execution, loop protection, dry-run |
| `01-architecture/demo-and-simulation.md` | Sandbox tenants, demo auth, simulator |
| `01-architecture/observability-and-testing.md` | Logging, tracing, test pyramid, CI |
| `02-domain/entities.md` | Entities and relationships per module |
| `02-domain/business-rules.md` | Invariants and rules with IDs |
| `02-domain/domain-events.md` | Integration event catalog and envelope |
| `03-modules/_template.md` | Template for per-module docs |
| `04-frontend/frontend-architecture.md` | Nx workspace, libs, state, realtime, i18n, design system |
| `04-frontend/apps-pages-and-flows.md` | Apps, pages per role, key user flows |
| `05-delivery/release-scope.md` | Exact scope of v0.1 … v1.0 |
| `05-delivery/roadmap.md` | Phases, tasks, acceptance criteria, timeline |
| `05-delivery/repository-structure.md` | Folder and solution layout |
| `05-delivery/conventions.md` | Coding, naming, git, API conventions |
| `05-delivery/definition-of-done.md` | Checklist for "done" |
| `05-delivery/performance-measurements.md` | Measured outbox drain and bundle size, with recommendations |
| `adr/README.md` | ADR index and template |
