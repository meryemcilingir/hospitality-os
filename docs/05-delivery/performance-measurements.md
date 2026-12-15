# Performance Measurements

Measurements taken on request of the owner. Each section states the setup, the numbers, where the time goes and a
recommendation. Recommendations are not applied until the owner approves them; applied ones are recorded with a
before/after measurement.

## 1. Outbox after a night audit (2026-12-15)

**Why:** the live-board E2E (`live-board.spec.ts`) waits up to 30 s for the first board state, because F-5 runs a night
audit just before it ("the outbox works through hundreds of events first").

**Setup:** Docker Compose stack on the development laptop (Windows 11, Docker Desktop/WSL2, 3.7 GB VM), one API
instance, demo template data (Aurora Boutique Hotel: 42 rooms, 24 in-house stays, business date 14 Dec 2026). No other
load. `POST /api/night-audits` as the front office manager; timings from the outbox (`occurred_at`, `processed_at`) and
inbox (`processed_at`) tables.

### Result

| | |
|---|---|
| Night audit request | 1.98 s (HTTP 200) |
| Events published | **97** in 2.28 s (while the audit's steps commit) |
| Drained | **3.76 s** after the first event; all `Processed`, no retries |
| Wait per event (occurred → processed) | avg 0.36–1.73 s per type, max 1.73 s |

| Outbox | Event | Count | Avg wait | Max wait |
|---|---|---:|---:|---:|
| billing | `charge-posted` | 24 | 0.53 s | 0.76 s |
| frontdesk | `room-charge-due` | 24 | 0.81 s | 1.12 s |
| frontdesk | `business-date-advanced` | 1 | 1.73 s | 1.73 s |
| frontdesk | `night-audit-completed` | 1 | 1.73 s | 1.73 s |
| housekeeping | `cleaning-task-created` (stayovers) | 17 | 0.87 s | 1.49 s |
| housekeeping | `room-cleanliness-changed` | 17 | 0.85 s | 1.47 s |
| reservations | `reservation-no-show` | 8 | 0.36 s | 0.38 s |
| reservations | `room-unassigned` | 5 | 0.37 s | 0.40 s |

Consumer deliveries in the window (one scope + transaction + inbox row each; time = gap to the next delivery, the
processor being strictly serial):

| Consumer | Deliveries | Total | Avg | Max |
|---|---:|---:|---:|---:|
| Insights `TimelineConsumer` | 68 | 1.32 s | 19.7 ms | 60 ms |
| Billing `RoomChargeDueConsumer` | 24 | 0.94 s | 39.3 ms | 292 ms (first, cold) |
| Insights `BoardCleanlinessConsumer` | 17 | 0.53 s | 31.1 ms | 61 ms |
| `BusinessDateAdvancedConsumer` (Housekeeping stayovers, Maintenance, …) | 4 | 0.42 s | 105 ms | 280 ms |
| Insights `BoardRoomUnassignedConsumer` | 5 | 0.17 s | 33.1 ms | 82 ms |
| Insights `BoardBusinessDateAdvancedConsumer` (renumbers all 42 rooms) | 1 | 0.05 s | 46.7 ms | 47 ms |

### Where the time goes

- **Processor batch size is not the limit.** No outbox reached the batch of 100 (largest: housekeeping with 34).
  At 150 rooms the charge events reach ~100 per outbox; the drain loop then simply runs once more.
- **One transaction per consumer delivery is the unit cost.** 97 events became ~120 deliveries at ~20–40 ms each,
  plus a claim and a mark-processed round trip per message: ≈ 39 ms per event end to end. Everything is serial:
  one processor, outbox by outbox, message by message, consumer by consumer.
- **Insights is the largest consumer, but not a hot spot per event.** Timeline + board take ≈ 2.1 s of the ≈ 3.4 s
  of consumer time (≈ 60 %), because nearly every event produces a timeline entry. The board's full renumbering on a
  new business date costs 47 ms for 42 rooms.
- **Order of the outboxes adds latency to the events that matter most for the screens.** The processor walks the
  outboxes in a fixed order (billing, frontdesk, housekeeping, …): `business-date-advanced` waited 1.73 s behind the
  room charges, and the stayover cleanliness changes ~1.5 s.
- **The 30 s timeout is not explained by the audit alone.** Locally the audit drains in under 4 s. Extrapolated to
  150 rooms (≈ 3.5× the events) it is ≈ 13 s on this machine. The E2E's extra margin more likely comes from the
  CI runner (2 vCPU running Postgres, API, nginx and Chromium) and from what precedes F-5 in the same run (the global
  setup playing missing demo days, F-1 and F-4).

### Recommendation (not applied)

1. **Measure in CI first** (cheap): let F-5 record the time until the outbox is empty after the audit (test
   annotation, like the live-board latency). That shows whether the 30 s are the outbox or the runner.
2. **Process the module outboxes in parallel** — one loop per outbox schema instead of one loop over all. Order within
   an outbox stays as it is; FrontDesk's events stop waiting behind Billing's. The processor is already safe to run in
   parallel (lease + inbox), so the change is small. Expected drain ≈ the slowest outbox instead of the sum.
3. **Only if still needed:** deliver a batch of messages to the same consumer in one transaction (inbox row per
   message, one commit), starting with the timeline. This changes the failure unit of the dispatcher (one bad message
   fails the batch) and needs an ADR.

The batch size (100) stays.

### Applied (2026-12-15, owner approved 1 and 2; 3 declined: no batch delivery)

1. **F-5 measures the drain.** `f5-night-audit.spec.ts` marks the newest outbox row before the audit, waits until no
   outbox has a `Pending`/`Processing` row and records an annotation `outbox drain` (events, first published → last
   processed, and per outbox the longest wait), also printed to the log of every CI run. It reads the tables with
   `psql` in the postgres container (`support/outbox.ts`); no endpoint exposes these numbers.
2. **One loop per module outbox** (`OutboxProcessorService`, messaging-and-consistency.md §3). Proven by
   `A_slow_consumer_holds_back_only_its_own_outbox` and `A_failing_outbox_does_not_stop_the_other_outboxes`; with the
   old single loop both fail (break attempt).

Before/after, same setup as above (fresh demo hotel, `docker compose down -v`, F-5 alone, local laptop):

| | Before (one loop) | After (loop per outbox) |
|---|---:|---:|
| Events | 97 | 97 |
| Drain (first published → last processed) | 2 992 ms | 2 557 ms |
| Longest wait — billing (24) | 972 ms | **40 ms** |
| Longest wait — frontdesk (26) | 1 250 ms | 1 205 ms |
| Longest wait — housekeeping (34) | 1 472 ms | 1 034 ms |
| Longest wait — reservations (13) | 507 ms | 669 ms |

- Billing's charges no longer wait for the other outboxes; housekeeping's stayover events arrive ≈ 0.4 s earlier.
- The drain cannot fall much further: the audit itself publishes for ≈ 2.3 s (its steps commit one after the other),
  and the last events (`business-date-advanced`, the stayovers it triggers) come at its end. What is left is the
  consumers of those last events, which run concurrently now.
- Reservations waits a little longer (507 → 669 ms): its consumers (Insights, Housekeeping) now share the database with
  four busy loops instead of one. Within noise of a single run; CI records the number on every run from now on.

## 2. Staff app initial bundle (2026-12-15)

**Setup:** `npx nx build staff --stats-json` (production, esbuild metafile), branch with task 2.5's rack redesign.

| Initial file | Raw | Transfer |
|---|---:|---:|
| shared vendor chunk | 390.7 kB | 96.0 kB |
| `main` | 156.6 kB | 38.5 kB |
| `styles` | 47.1 kB | 8.8 kB |
| **Total** | **594.3 kB** | **143.3 kB** |

What is in it (bytes per package in the output, from the metafile):

| Package | kB | Where | Needed at start? |
|---|---:|---|---|
| `@angular/core` | 184 | vendor | yes |
| `@angular/router` | 96 | main | yes |
| `@angular/material` (form-field chunk) | 72 | vendor | **no** — see below |
| `@microsoft/signalr` | 65 | main | **no** — only after sign-in |
| `@angular/forms` | 58 | vendor | **no** — pulled in by the form field |
| `@angular/cdk` (a11y, observers, layout…) | 37 | vendor | partly |
| `@angular/common` | 32 | vendor | yes |
| `rxjs` | 27 | vendor | yes |
| Transloco | 17 | vendor | yes (login is translated) |
| `@angular/platform-browser` | 16 | vendor | yes |
| `shared/api-client` | 16 | vendor | partly |
| Own code (stores, realtime, tokens, shell…) | ≈ 20 | main | yes |

- **Non-lazy pages: none.** Every page and the shell layout are `loadComponent` routes. The Material component
  chunk (≈ 299 kB raw) is lazy and loads with the first signed-in screen.
- **Material + Forms in the initial bundle come from one line:** `provideUi()` (app config) imports
  `MAT_FORM_FIELD_DEFAULT_OPTIONS` from `@angular/material/form-field`, which keeps the whole form-field chunk — and
  with it `@angular/forms` and parts of the CDK — in the start bundle. **Experiment** (provider removed, built,
  reverted; not committed): **594.3 kB → 455.8 kB (−138.6 kB)**.
- **SignalR** is in `main` because the hub connection factory imports it statically, although the connection is only
  opened after sign-in.
- **Icon font (outside the JS budget, but the biggest download):**
  `material-symbols-outlined-latin-fill-normal.woff2` is **1.1 MB** — the full variable font with the fill axis — and
  it is needed for the first screen. The app uses about 70 icons.

### Recommendation to get below 500 kB (not applied)

1. **Move the form-field defaults out of the app config** — provide them on the routes/components that have forms, or
  set `appearance`/`subscriptSizing` in the `shared/ui` wrappers. Measured: **456 kB**, under the budget on its own.
2. **Load SignalR on demand** — `await import('@microsoft/signalr')` in the hub connection factory (it becomes async;
  the connection starts after sign-in anyway). Estimated −65 kB → **≈ 391 kB**.
3. **Subset the icon font** to the icons in use (`pyftsubset` at build time, or the `icon_names` subset of the font
  service), with a check that fails when an unsubsetted icon name is used. Estimated 1.1 MB → **≈ 30–50 kB**: does
  not touch the JS budget but is the largest saving for a phone on hotel Wi-Fi.

Transloco, the router and Angular core stay; together with `common`, `rxjs` and `platform-browser` they are the floor (≈ 370 kB raw).

### Applied (2026-12-15, owner approved 1–3)

| | Before | After |
|---|---:|---:|
| Initial JS (raw) | 603.7 kB¹ | **395.6 kB** |
| Initial JS (transfer) | — | **100.9 kB** |
| Icon font | 1 120 kB | **24.3 kB** (97 icons) |

¹ main at the time of the change, from its CI build (tasks 2.2/2.4/2.7 had added ≈ 9 kB since the measurement above).

1. **Form-field defaults off the root config.** `provideUi()` (form-field defaults plus the dialog services, so dialog
   content sees them) is provided on the app's one lazy top-level route; the root config no longer imports
   `@angular/material`. F-3 checks that a dialog's form field has the outline appearance.
2. **SignalR on demand.** `HUB_CONNECTION_FACTORY` imports `@microsoft/signalr` dynamically; `RealtimeConnection.start()`
   tolerates a stop while the client loads and retries a failed load like a failed start (unit tests).
3. **Icon font subset at build time** (ADR-0017): Nx target `staff:icon-font` before every build and dev server scans
   the sources for icon names and writes a HarfBuzz subset; fails above 100 kB.

**Budgets enforced in CI:** initial JS error at 500 kB (warning 450 kB) in `apps/staff/project.json`; the icon font
step fails the build above 100 kB. Break attempt: `provideUi()` back in the root config → 619.4 kB, build fails with
"bundle initial exceeded maximum budget".

### CI note on §1 (2026-12-15)

The first CI runs with the drain measurement (2 vCPU runner, F-1…F-4 before F-5) report ≈ 7–8 s for ≈ 100 events, the
longest waits in housekeeping (6.6 s) or frontdesk (7.5 s) depending on the run, while billing stays at ≈ 25–40 ms.
With one loop per outbox the drain is now bound by the slowest single module and by runner CPU, not by the order of
the outboxes. To be watched in later runs before any further change.
