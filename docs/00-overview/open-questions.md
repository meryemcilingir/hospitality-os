# Open Questions

Decisions not yet taken. Each has a recommendation; nothing here is approved until the owner decides and, where relevant, an ADR is written. Resolve each item before the phase that needs it. Resolved items move to the **Resolved** section at the end of this file.

## Open

| # | Question | Needed by | Options | Recommendation |
|---|---|---|---|---|
| Q1 | Product name and domain | v0.1 landing | — | Short, pronounceable in EN/TR/DE; check trademark (EUIPO, TÜRKPATENT) and domain availability before using it publicly. |
| Q5 | API client generation | Phase 0 (task 0.12) | ng-openapi-gen · Orval | Generate from OpenAPI; hand-written clients are ruled out (they drift). **Owner decision (2026-12-12):** choose between ng-openapi-gen and Orval after a short spike in Phase 0, comparing generated code against our conventions (standalone, signals, typed errors via ProblemDetails). Record the result here and in `CLAUDE.md`. |
| Q10 | Public hosting of the demo | v0.1 release | Free tiers (volatile) · small paid VPS · local-only + video | Do not depend on free tiers. Plan: Docker Compose on any small VM; if no budget, publish video + GIFs and run the live demo on request. |
| Q11 | Email delivery (invitations, notifications) | v0.2 | SMTP adapter with dev catcher (e.g., Mailpit) · provider free tier | Adapter interface + **Mailpit** in Docker for dev/demo; real provider later. |
| Q12 | Real AI provider for non-demo use | v0.3 | Gemini paid tier · other providers | Keep abstraction; decide on paid provider only when a real customer exists. Public demo uses `SimulatedAiProvider` by default. |
| Q13 | File storage | v0.2 (photos on work orders) | Local disk volume · S3-compatible (MinIO) | Local volume behind `IFileStorage`, tenant-prefixed paths; MinIO later if needed. |
| Q14 | Landing page rendering | v0.1 | Angular SSG (prerender) · SSR | **Static prerender** (no server needed). |

## Resolved

| # | Question | Decision | Decided | Rationale |
|---|---|---|---|---|
| Q2 | UI component library | **PrimeNG** (MIT) with a custom theme | 2026-12-12, owner | A PMS needs data-heavy components (tables, calendars, schedulers) out of the box; the design system stays in our tokens and is wrapped by `libs/shared/ui`. |
| Q3 | CSS approach | **Tailwind CSS** for layout/utilities + **CSS variables** for design tokens | 2026-12-12, owner | Tokens as CSS variables enable dark mode and tenant accent colour at runtime; Tailwind keeps layout code short. |
| Q4 | Frontend state management | **NgRx SignalStore** (MIT) for feature stores; plain signals for local component state | 2026-12-12, owner | Signal-native, small API, consistent structure across feature stores. |
| Q6 | Frontend i18n library | **Transloco** (MIT) | 2026-12-12, owner | The guest app must switch language at runtime without reload; Angular built-in i18n builds one bundle per locale. |
| Q7 | Request validation | **FluentValidation** (Apache-2.0) | 2026-12-12, owner | One validator per command, runs in the dispatcher validation behaviour. |
| Q8 | Local observability UI | **.NET Aspire Dashboard** (standalone container) | 2026-12-12, owner | Free, receives OTLP logs/traces/metrics, one container in Docker Compose. Dev/demo only. |
| Q15 | Frontend unit test runner | **Vitest** (MIT), run by Angular's `@angular/build:unit-test` builder with jsdom | 2026-12-12, owner | Angular CLI's default runner since v21; fast, ESM-native, no extra Vite plugin. Nx generators default to `unitTestRunner: vitest-angular`. |
| Q9 | Scheduled jobs | **`BackgroundService` + `PeriodicTimer`**; Quartz.NET (Apache-2.0) only if per-property schedules become complex | 2026-12-12, owner | No extra dependency for a handful of fixed-interval jobs; first used by the maintenance service (task 0.11b, ADR-0014). |
