# Reservations Module

Status: In progress (task 1.2 done) · Schema: `reservations` · Owner docs: `modules.md` row #4 · First release: v0.1

## 1. Purpose
Source of truth for rate plans, daily rates, room-type inventory, reservations, room assignments, cancellation policies and availability search. It does **not** own the stay lifecycle (FrontDesk) or money postings (Billing).

All rows are tenant- and property-scoped (`tenant_id`, `property_id`, forced RLS); every feature works on the property selected in the session (403 `tenant.property_context_missing` without one) and needs its settings (422 `reservations.property_not_configured` before PropertySetup has them).

**"Today" of the property.** Reservations cannot read FrontDesk's business date: the sync graph is FrontDesk → Reservations (modules.md §3), never the reverse. Features use the property's **local calendar date** (`IClock` + the property time zone from `IPropertySetupApi`). When FrontDesk introduces the business date (1.8, 1.12) it passes it to the commands that need it (late arrivals before night audit, F1).

## 2. Aggregates and key entities

| Entity | Invariants |
|---|---|
| **CancellationPolicy** | Code unique per property; free until 0–1440 h before arrival; penalty `FirstNight` (value 0), `Percent` (0 < p ≤ 100, two decimals) or `Fixed` (> 0, property currency). Changes affect only future bookings (R3, snapshot). `[Audited]`. |
| **RatePlan** | Code unique per property; meal plan; cancellation policy of the same property. v0.1 (release-scope.md): **one base plan (BAR) per property** — unique partial index `ux_rate_plans_one_base_plan_per_property` — and any number of plans **derived** from it by `PercentOff` (0 < p < 100, two decimals; check constraint). Inactive plans are not sold; derived plans of an inactive base plan neither. `[Audited]`. |
| **DailyRate** | Price of one night of a room type for the **base** plan: PK `(tenant_id, rate_plan_id, room_type_id, date)`, `amount numeric(19,4) > 0` + `currency char(3)` = property currency (B4). Derived plans have none: nightly price = base × (1 − p/100), `Money.Multiply` (half away from zero, 4 decimals). Not audited per row (bulk grid). |

## 3. Features (vertical slices)
| Feature | Type | Endpoint | Permission | Rules | Release | Status |
|---|---|---|---|---|---|---|
| List/Create/UpdateCancellationPolicy | Query / Commands | `GET, POST /api/cancellation-policies`, `PUT /api/cancellation-policies/{id}` | `rates.manage` | R3 | v0.1 | ☑ |
| List/Create/UpdateRatePlan | Query / Commands | `GET, POST /api/rate-plans`, `PUT /api/rate-plans/{id}` | `rates.manage` | R3 | v0.1 | ☑ |
| SetDailyRates | Command | `PUT /api/rate-plans/{id}/daily-rates` `{roomTypeIds, from, to, daysOfWeek?, amount}` | `rates.manage` | B4 | v0.1 | ☑ |
| GetRateGrid | Query | `GET /api/rate-plans/{id}/daily-rates?from&to` (default 14 days from today) | `rates.manage` | — | v0.1 | ☑ |

Rate grid rules: inclusive `[from, to]`, at most 731 days per edit and 366 per read; `daysOfWeek` ISO 1 (Mon) … 7 (Sun); dates before the property's today → 422 `reservations.rates_in_the_past`; amount in another currency → 422 `reservations.currency_mismatch`; a derived plan → 422 `reservations.rate_plan_derived`; a room type of another property → 404. The edit is one set-based `INSERT … SELECT … ON CONFLICT DO UPDATE` (up to 731 days × all room types in one statement).

## 4. Contracts exposed (`Reservations.Contracts`)
- Ids: `ReservationId`, `RatePlanId`.
- Queries / commands: none yet (FrontDesk needs them from 1.8).

Sync dependencies: `PropertySetup.Contracts` (`IPropertySetupApi`: settings, room types).

## 5. Events
- Published: none yet. `reservations.rates-changed` is v0.4.
- Consumed: none yet.

## 6. Realtime
None yet.

## 7. Data
`reservations.cancellation_policies`, `reservations.rate_plans` (FK to policy and parent plan, `RESTRICT`), `reservations.daily_rates` (FK to plan, `CASCADE`; index `tenant_id, property_id, date` for availability search). Forced RLS and EF tenant query filters on every table. Migration: `dotnet ef migrations add <Name> --project src/Modules/Reservations/HospitalityOS.Modules.Reservations --startup-project src/Modules/Reservations/HospitalityOS.Modules.Reservations --output-dir Infrastructure/Migrations`.

Seed (`scripts/seed/dev-seed.sql`): policies FLEX (48 h, first night), ADV (7 days, 50 %), NRF (100 %); plans BAR (base), ADV (−10 %), NRF (−15 %); BAR prices per room type for 730 days from the hotel's date (STD/TWN 110, DLX 150, FAM 180, STE 260 EUR; Fri/Sat +20 %).

## 8. Tests
`HospitalityOS.Modules.Reservations.Tests` (HTTP with real sessions, Testcontainers):
- Rates: one base plan, derived needs the base; percent-off validation; grid write and read, derived price `123.45 × 0.90 = 111.1050`; weekday selection and overwrite; currency, past dates, derived plan, foreign room type, range and zero amount refused; policy penalty validation and code uniqueness; REC/HKS refused.
- Dev seed: 3 plans, BAR prices on day 730, NRF price of STD today.
- Tenant isolation suite: B's rate plans and policies in routes and bodies.

## 9. Open issues / decisions
- Overbooking limits per date (R8) are set by a later feature; seeded inventory uses 0.
