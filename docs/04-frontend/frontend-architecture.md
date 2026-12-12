# Frontend Architecture

## 1. Workspace

Nx monorepo under `frontend/`, Angular latest stable.

| App | Purpose | Rendering | Notes |
|---|---|---|---|
| `staff` | All staff roles (front desk, HK, maintenance, kitchen, service, management, settings) and the demo shell | SPA, PWA (installable) | Role-based shells; mobile-first for floor roles |
| `guest` | QR guest experience | SPA, PWA, very small bundle (< 200 kB initial JS gzip target) | No login; guest access token; runtime language switch; RTL |
| `landing` | Product/portfolio page, engineering deep dive | Static prerender (SSG) | No backend dependency except "Open live demo" |
| `admin` (v1.0) | Platform admin | SPA | Until then, platform functions are API-only + seed |
| `staff-e2e`, `guest-e2e` | Playwright tests | — | Also record demo GIFs/videos |

**Why one staff app with shells, not six apps:** shared auth, realtime connection, design system and navigation; role shells are lazy-loaded route trees, so a housekeeper's phone only downloads housekeeping code. **Why a separate guest app:** different security model (no staff code shipped to guests), much smaller bundle, different UX.

## 2. Libraries (Nx libs)

```
libs/
├── shared/
│   ├── ui/                 design system components (wrapping the chosen UI library — Q2)
│   ├── design-tokens/      CSS variables, themes (light/dark), tenant accent colour
│   ├── api-client/         generated from backend OpenAPI (Q5) — never hand-edited
│   ├── realtime/           SignalR connection service, stream stores, resync logic
│   ├── auth/               token storage, refresh, interceptors, guards, permission directive
│   ├── i18n/               translation loading (Q6), locale/RTL handling, formatters
│   └── util/               pure helpers (dates in property timezone, money formatting)
├── staff/
│   ├── shell/              layout, navigation by role, property switcher, notification bell
│   ├── feature-front-desk/ feature-reservations/ feature-housekeeping/ feature-maintenance/
│   ├── feature-kitchen/    feature-service/ feature-management/ feature-settings/
│   ├── feature-demo/       demo shell, role switcher, multi-panel, isolation playground, simulator controls
│   └── data-access-*/      feature stores per domain
└── guest/
    ├── shell/
    └── feature-home/ feature-room-service/ feature-requests/ feature-concierge/ feature-bill/ feature-preferences/
```

Nx module boundary rules (`@nx/enforce-module-boundaries` with tags): `scope:guest` cannot import `scope:staff`; `type:feature` → `type:data-access|ui|util`; `type:ui` imports only `type:ui|util`.

## 3. Patterns

- Standalone components only; `OnPush` everywhere; **zoneless** change detection.
- Signals for state; feature stores (Q4: NgRx SignalStore recommended) per domain, e.g. `RoomBoardStore`, `MyTasksStore`.
- New control flow (`@if`, `@for`, `@defer` for heavy panels).
- HTTP via generated client; interceptors add `Authorization`, `X-Correlation-Id`, `Idempotency-Key` (for marked commands), and handle 401 refresh.
- Commands are **optimistic only when safe** (task status changes); money/inventory commands wait for the server.
- Forms: typed reactive forms; server validation errors mapped to fields (ProblemDetails `errors`).
- Errors: global ProblemDetails handler → toast + inline; concurrency 409 → "This item changed. Reload?" dialog.

## 4. Realtime on the client

- One SignalR connection per app session (`shared/realtime`).
- Each store subscribes to message types it cares about and applies them to its signal state.
- On reconnect: each active store calls its `resync()` (REST refetch) — see `docs/01-architecture/realtime.md`.
- Connection status indicator in the shell.

## 5. Permissions in the UI

- Token-derived permission set loaded at login (`GET /api/me/permissions?propertyId=`).
- `*hasPermission="'folio.view'"` structural directive and route guards hide what users can't use.
- The UI is a convenience; the API is the enforcement (never rely on hidden buttons).

## 6. Design system

- Tokens: colour (semantic: `--color-status-dirty`, `--color-status-ooo`…), spacing, radius, typography, elevation, motion.
- Room status colours are consistent everywhere (board, lists, badges) and never the only signal (icons + text for accessibility).
- Dark mode from day one (kitchen and night shift use).
- Touch targets ≥ 44 px on floor-staff screens; one-hand reachable primary actions on mobile.
- Empty, loading (skeletons), error and offline states designed for every list.
- Motion: subtle highlight animation when a live update arrives (the "it's alive" moment in the demo).

## 7. i18n

- Staff: EN (default), TR. Guest: EN, TR, DE, RU, AR (RTL).
- Runtime language switch (Q6 → Transloco recommended); lazy-loaded translation files per feature.
- Dates/times always shown in **property timezone**, money in property currency, formatted with the user's locale.
- Content from the tenant (menu items, FAQ) is stored multilingual (`i18n` jsonb) with fallback to the default language.

## 8. PWA and offline

- v0.x: installable PWAs, cached shell/assets, clear offline banner; commands disabled offline.
- v1.0: offline queue for housekeeping/maintenance status updates (idempotency keys make replay safe).

## 9. Quality

- Unit tests for stores and pure logic; component tests for complex components (room board cell, KDS ticket).
- Playwright E2E for key flows (see `apps-pages-and-flows.md` §4) and for demo recording.
- Lighthouse budget for guest app and landing (performance ≥ 90, accessibility ≥ 95).
