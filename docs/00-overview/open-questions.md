# Open Questions

Decisions not yet taken. Each has a recommendation; nothing here is approved until the owner decides and, where relevant, an ADR is written. Resolve each item before the phase that needs it.

| # | Question | Needed by | Options | Recommendation |
|---|---|---|---|---|
| Q1 | Product name and domain | v0.1 landing | — | Short, pronounceable in EN/TR/DE; check trademark (EUIPO, TÜRKPATENT) and domain availability before using it publicly. |
| Q2 | UI component library | Phase 0 | PrimeNG · Angular Material + CDK · Spartan/Tailwind (headless) | **PrimeNG** (MIT) with a custom theme: a PMS needs data-heavy components (tables, calendars, schedulers) out of the box; the design system stays in our tokens. |
| Q3 | CSS approach | Phase 0 | Tailwind · SCSS + design tokens | **Tailwind** for layout/utilities + CSS variables for tokens (dark mode, tenant accent colour). |
| Q4 | Frontend state management | Phase 0 | NgRx SignalStore · plain services with signals | **NgRx SignalStore** (MIT) for feature stores; plain signals for local component state. |
| Q5 | API client generation | Phase 0 | ng-openapi-gen · Orval · hand-written | Generate from OpenAPI (either tool); decide after a 1-hour spike. Hand-written clients drift. |
| Q6 | Frontend i18n library | Phase 0 | Angular built-in i18n · Transloco | **Transloco** (MIT): the guest app must switch language **at runtime** without reload; built-in i18n builds one bundle per locale. |
| Q7 | Request validation | Phase 0 | FluentValidation · DataAnnotations · hand-written | **FluentValidation** (Apache-2.0). |
| Q8 | Local observability UI | Phase 0 | .NET Aspire Dashboard (standalone container) · Seq · Grafana stack | **Aspire Dashboard** for dev: free, receives OTLP logs/traces/metrics, one container. |
| Q9 | Scheduled jobs | Phase 1 | `BackgroundService` + `PeriodicTimer` · Quartz.NET · Hangfire | Start with **BackgroundService**; adopt Quartz.NET (Apache-2.0) only if per-property schedules become complex. |
| Q10 | Public hosting of the demo | v0.1 release | Free tiers (volatile) · small paid VPS · local-only + video | Do not depend on free tiers. Plan: Docker Compose on any small VM; if no budget, publish video + GIFs and run the live demo on request. |
| Q11 | Email delivery (invitations, notifications) | v0.2 | SMTP adapter with dev catcher (e.g., Mailpit) · provider free tier | Adapter interface + **Mailpit** in Docker for dev/demo; real provider later. |
| Q12 | Real AI provider for non-demo use | v0.3 | Gemini paid tier · other providers | Keep abstraction; decide on paid provider only when a real customer exists. Public demo uses `SimulatedAiProvider` by default. |
| Q13 | File storage | v0.2 (photos on work orders) | Local disk volume · S3-compatible (MinIO) | Local volume behind `IFileStorage`, tenant-prefixed paths; MinIO later if needed. |
| Q14 | Landing page rendering | v0.1 | Angular SSG (prerender) · SSR | **Static prerender** (no server needed). |
