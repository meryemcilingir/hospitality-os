# Reservations Module

Status: In progress (tasks 1.2–1.4 done) · Schema: `reservations` · Owner docs: `modules.md` row #4 · First release: v0.1

## 1. Purpose
Source of truth for rate plans, daily rates, room-type inventory, reservations, room assignments, cancellation policies and availability search. It does **not** own the stay lifecycle (FrontDesk) or money postings (Billing).

All rows are tenant- and property-scoped (`tenant_id`, `property_id`, forced RLS); every feature works on the property selected in the session (403 `tenant.property_context_missing` without one) and needs its settings (422 `reservations.property_not_configured` before PropertySetup has them).

**"Today" of the property.** Reservations cannot read FrontDesk's business date: the sync graph is FrontDesk → Reservations (modules.md §3), never the reverse. Features use the property's **local calendar date** (`IClock` + the property time zone from `IPropertySetupApi`). When FrontDesk introduces the business date (1.8, 1.12) it passes it to the commands that need it (late arrivals before night audit, F1).

## 2. Aggregates and key entities

| Entity | Invariants |
|---|---|
| **CancellationPolicy** | Code unique per property; free until 0–1440 h before arrival; penalty `FirstNight` (value 0), `Percent` (0 < p ≤ 100, two decimals) or `Fixed` (> 0, property currency). Changes affect only future bookings (R3, snapshot). `[Audited]`. |
| **RatePlan** | Code unique per property; meal plan; cancellation policy of the same property. v0.1 (release-scope.md): **one base plan (BAR) per property** — unique partial index `ux_rate_plans_one_base_plan_per_property` — and any number of plans **derived** from it by `PercentOff` (0 < p < 100, two decimals; check constraint). Inactive plans are not sold; derived plans of an inactive base plan neither. `[Audited]`. |
| **RoomTypeInventory** | One row per room type and night, PK `(tenant_id, room_type_id, date)`, for a rolling horizon `[today, today + 729]`. R1: `sold + blocked ≤ physical_count − out_of_order + overbooking_limit`, enforced by bookings with optimistic concurrency on `xmin` (`IsRowVersion`). No database check for R1 itself — reality may break it (M1) and must still be stored; counts are `≥ 0` (check constraint). `available = physical − ooo + limit − sold − blocked` (negative while in conflict). |
| **DailyRate** | Price of one night of a room type for the **base** plan: PK `(tenant_id, rate_plan_id, room_type_id, date)`, `amount numeric(19,4) > 0` + `currency char(3)` = property currency (B4). Derived plans have none: nightly price = base × (1 − p/100), `Money.Multiply` (half away from zero, 4 decimals). Not audited per row (bulk grid). |

## 3. Features (vertical slices)
| Feature | Type | Endpoint | Permission | Rules | Release | Status |
|---|---|---|---|---|---|---|
| List/Create/UpdateCancellationPolicy | Query / Commands | `GET, POST /api/cancellation-policies`, `PUT /api/cancellation-policies/{id}` | `rates.manage` | R3 | v0.1 | ☑ |
| List/Create/UpdateRatePlan | Query / Commands | `GET, POST /api/rate-plans`, `PUT /api/rate-plans/{id}` | `rates.manage` | R3 | v0.1 | ☑ |
| SetDailyRates | Command | `PUT /api/rate-plans/{id}/daily-rates` `{roomTypeIds, from, to, daysOfWeek?, amount}` | `rates.manage` | B4 | v0.1 | ☑ |
| GetRoomTypeInventory | Query | `GET /api/room-type-inventory?from&to` (default 14 days, ≤ 366) | `reservations.view` | R1 | v0.1 | ☑ |
| ExtendInventoryHorizon | Command (job, no endpoint) | — | — (system) | R1 | v0.1 | ☑ |
| SearchAvailability | Query | `GET /api/availability?arrival&departure&adults=2&children=0` | `reservations.view` | R1, R2, R9 | v0.1 | ☑ |
| GetRateGrid | Query | `GET /api/rate-plans/{id}/daily-rates?from&to` (default 14 days from today) | `rates.manage` | — | v0.1 | ☑ |

Availability search (task 1.4): the nights `[arrival, departure)` (R2; departure > arrival, at most 730 nights, arrival not before the property's today → 422 `reservations.arrival_in_the_past`); room types with `maxOccupancy ≥ adults + children` (R9); `available` = minimum over the nights of `physical − ooo + limit − sold − blocked`, never below 0 and 0 when a night has no inventory row (R1); sold-out types stay listed for alternatives (F-4). Per room type every **sellable** plan (active; derived only with an active base) that has a base price for every night, with total, nightly prices and its cancellation policy. Pricing is `StayPricing` — the same code books in 1.5. Three queries: an aggregate over inventory `(tenant, property, date)`, base rates of the range, plans + policies; p95 31 ms on the template hotel (42 rooms, 730 days, in-process HTTP incl. authentication).

Rate grid rules: inclusive `[from, to]`, at most 731 days per edit and 366 per read; `daysOfWeek` ISO 1 (Mon) … 7 (Sun); dates before the property's today → 422 `reservations.rates_in_the_past`; amount in another currency → 422 `reservations.currency_mismatch`; a derived plan → 422 `reservations.rate_plan_derived`; a room type of another property → 404. The edit is one set-based `INSERT … SELECT … ON CONFLICT DO UPDATE` (up to 731 days × all room types in one statement).

## 4. Contracts exposed (`Reservations.Contracts`)
- Ids: `ReservationId`, `RatePlanId`.
- Queries / commands: none yet (FrontDesk needs them from 1.8).

Sync dependencies: `PropertySetup.Contracts` (`IPropertySetupApi`: settings, room types).

## 5. Events
- Published: `reservations.inventory-conflict-detected` (reason `PhysicalCountReduced`) when a recount leaves `sold + blocked` above the sellable count; `affectedReservationIds` is filled from task 1.5 on. `reservations.rates-changed` is v0.4.
- Consumed (inbox `reservations.inbox_messages`): `property.room-type-changed`, `property.room-changed`, `property.settings-changed` → **InventorySync** of the event's property.

### Inventory sync and daily job (task 1.3)
`InventorySync.SyncAsync(property)` is set-based and idempotent: (1) inserts the missing rows of `[today, today + 729]` for every room type with its active room count (`ON CONFLICT DO NOTHING`); (2) sets `physical_count` from today on where it differs (`UPDATE … RETURNING` whether R1 now fails); (3) deletes future rows of deleted room types holding nothing; (4) publishes one conflict event per room type whose recount broke R1 — reality wins (M1 analogy), nothing is reassigned or cancelled. Past nights are never touched. A property without settings has no "today" and is skipped; configuring it (`property.settings-changed`) creates its inventory.

The daily job (owner decision 2026-12-13, ADR-0014 note) is a scheduled property command: `AddPropertyJob<ExtendInventoryHorizon>("reservations.inventory-horizon", "reservations", "room_type_inventory")`. `hos_platform` lists the distinct `(tenant_id, property_id)` pairs — a column-level grant on these two columns only — and the command runs per property as `hos_app` in that tenant (T4), running the same sync. Settings `Scheduling:Enabled` (default true; off in tests) and `Scheduling:Interval` (default 1 day; first run at start).

## 6. Realtime
None yet.

## 7. Data
`reservations.cancellation_policies`, `reservations.rate_plans` (FK to policy and parent plan, `RESTRICT`), `reservations.daily_rates` (FK to plan, `CASCADE`; index `tenant_id, property_id, date` for availability search), `reservations.room_type_inventory` (index `tenant_id, property_id, date`), outbox and inbox. Forced RLS and EF tenant query filters on every table. Migration: `dotnet ef migrations add <Name> --project src/Modules/Reservations/HospitalityOS.Modules.Reservations --startup-project src/Modules/Reservations/HospitalityOS.Modules.Reservations --output-dir Infrastructure/Migrations`.

Seed (`scripts/seed/dev-seed.sql`): policies FLEX (48 h, first night), ADV (7 days, 50 %), NRF (100 %); plans BAR (base), ADV (−10 %), NRF (−15 %); BAR prices per room type for 730 days from the hotel's date (STD/TWN 110, DLX 150, FAM 180, STE 260 EUR; Fri/Sat +20 %); inventory for 730 nights with the active room counts (42 rooms).

## 8. Tests
`HospitalityOS.Modules.Reservations.Tests` (HTTP with real sessions, Testcontainers):
- Rates: one base plan, derived needs the base; percent-off validation; grid write and read, derived price `123.45 × 0.90 = 111.1050`; weekday selection and overwrite; currency, past dates, derived plan, foreign room type, range and zero amount refused; policy penalty validation and code uniqueness; REC/HKS refused.
- Inventory (`InventoryTests`): room type + rooms through the API → 730 nights counting active rooms (none on day 730); inventory appears once settings are configured; deactivation and type change recount from today on, past nights unchanged; R1 broken by deactivating a sold room → applied and `inventory-conflict-detected` with the date (available −1); deleting an unused type removes its rows; the daily job restores the missing last night in two tenants, each row in its own tenant.
- Availability (`AvailabilityTests`): minimum over the nights (R1), departure night not consumed / arrival night consumed (R2), sold-out and conflicting types listed with 0, R9 filter, BAR and derived totals with nightly prices and policy, plans without full prices and derived plans of an inactive base not offered, departure = arrival 400, arrival in the past 422, **p95 < 300 ms** over 100 random searches on the dev seed.
- Platform role (`DatabaseRoleTests`): column privileges on the inventory are exactly `tenant_id, property_id`, no table-wide right; `SELECT *`, `SELECT sold`, `UPDATE`, `DELETE` refused (PostgreSQL still allows `count(*)` with any column privilege).
- Dev seed: 3 plans, BAR prices on day 730, NRF price of STD today; 42 rooms of inventory on day 1 and day 730.
- Tenant isolation suite: B's rate plans and policies in routes and bodies.

## 9. Open issues / decisions
- Overbooking limits per date (R8) are set by a later feature; seeded inventory uses 0.
