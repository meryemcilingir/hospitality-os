# FrontDesk Module

Status: In progress (task 1.8 done) · Schema: `frontdesk` · Owner docs: `modules.md` row #5 · First release: v0.1

## 1. Purpose
Source of truth for stays, check-in/out, walk-in, extension, room move, no-show handling in the night audit, the
**business date** and the **occupancy dimension** of rooms (ADR-0005). It does **not** own folio entries (Billing),
reservations or inventory (Reservations).

All rows are tenant- and property-scoped (forced RLS, EF tenant filters); features work on the property selected in the
session (403 `tenant.property_context_missing` without one).

## 2. Aggregates and key entities
| Entity | Invariants |
|---|---|
| **BusinessDay** (one per property) | Starts at the property's local calendar date when first needed (insert-if-missing); `Open` → `Auditing` → (date + 1) `Open`; moves only through a completed night audit and never backward (F8); `xmin` row version. While `Auditing`, check-in (and later walk-in, check-out) answer 409 `frontdesk.night_audit_running`. |
| **Stay** | One per reservation line (unique `tenant_id, line_id`); `InHouse` → `CheckedOut`; arrival = business date of the check-in; `expected_departure > arrival`; current room; walk-in flag; `xmin`. |
| **RoomOccupancy** | Dimension 1 of the room status: `Vacant`/`Occupied` with the stay; at most one occupied room per stay (unique partial index); a room occupied by another stay cannot be checked into (409 `frontdesk.room_occupied`). |
| **CheckInOverride** | F1: check-in into a room that is not clean/inspected, with the receptionist's reason; `[Audited]` (who, when, why in `audit.audit_logs`). |

## 3. Features (vertical slices)
| Feature | Type | Endpoint | Permission | Rules | Release | Status |
|---|---|---|---|---|---|---|
| CheckInGuest | Command, idempotent (E5) | `POST /api/stays` `{reservationId, lineId, overrideReason?}` + `Idempotency-Key` | `stays.check-in` | F1, F2, M4, ADR-0016 | v0.1 | ☑ |
| GetStay | Query | `GET /api/stays/{id}` | `reservations.view` | — | v0.1 | ☑ |
| GetBusinessDay | Query | `GET /api/business-day` | `reservations.view` | F8 | v0.1 | ☑ |

**Check-in** (atomic stay operation, ADR-0016): open business day (else 409/422) → readiness of the line's assigned room:
**M4** out of order / out of service → 422 `frontdesk.room_out_of_service` (no override); **F1** dirty or cleaning →
422 `frontdesk.room_not_ready` unless `overrideReason` is given, then the override is recorded and audited →
`IReservationsApi.CheckInAsync(reservation, line, businessDate)` (Reservations: confirmed or in house, arrival = business
date, active assignment for the night → `InHouse`) → stay, occupancy, events. Everything is one transaction: a failure in
FrontDesk rolls back the reservation status, a failure in Reservations leaves no stay and no occupied room (tested by
fault injection from both sides).

**Room readiness port** (`IRoomReadiness`): the operational (Maintenance) and cleanliness (Housekeeping) dimensions are
queried synchronously (ADR-0005). Those modules come in phase 2; until then `NoRoomReadinessData` answers "in service,
cleanliness unknown" (no block, no warning). Tasks 2.1 and 2.3 replace it and add the sync dependencies
FrontDesk → Housekeeping/Maintenance (modules.md §3) (owner decision 2026-12-13). The check logic is tested now with a fake.

## 4. Contracts exposed (`FrontDesk.Contracts`)
- Integration events only (below). Queries for GuestServices and Dining (active stay lookup) follow in v0.2.

Sync dependencies: `Reservations.Contracts` (`IReservationsApi`; writes only in ADR-0016 operations), `PropertySetup.Contracts`
(settings for the first business date, room numbers).

## 5. Events
- Published (outbox `frontdesk.outbox_messages`): `frontdesk.stay-checked-in` (stay, reservation, line, room, `guestIds` empty until Guests, vip, business date, expected departure, walk-in), `frontdesk.room-occupancy-changed`.
- Consumed: none yet. Billing opens the folio from `stay-checked-in` (task 1.10); Insights follows in 2.5.

## 6. Realtime
None yet (board updates come with Insights, 2.5).

## 7. Data
`frontdesk.business_days` (PK `property_id`), `frontdesk.stays` (unique `tenant_id, line_id`), `frontdesk.room_occupancy`
(PK `tenant_id, room_id`; unique partial `tenant_id, stay_id`), `frontdesk.check_in_overrides`, outbox. Migration:
`dotnet ef migrations add <Name> --project src/Modules/FrontDesk/HospitalityOS.Modules.FrontDesk --startup-project src/Modules/FrontDesk/HospitalityOS.Modules.FrontDesk --output-dir Infrastructure/Migrations`.

## 8. Tests
`HospitalityOS.Modules.FrontDesk.Tests` (HTTP, Testcontainers; a second API instance with a fake readiness port):
- F2 check-in: stay `InHouse`, reservation `InHouse`, room occupied, business date = local date, events.
- F1: second check-in of a line 409, arrival tomorrow 422, no room 422, cancelled reservation 422.
- **ADR-0016 rollback**: fault injected on `frontdesk.stays` INSERT → reservation stays `Confirmed` (and the retry succeeds); fault on `reservations.reservations` UPDATE → no stay, no occupied room, no event.
- **M4** (fake: out of order / out of service) → 422 even with a reason; **F1** (fake: dirty) → 422 without reason, 201 with reason and an audit entry containing the state and the reason.
- HKS 403. Tenant isolation suite: B's stay id in routes and bodies.
- Deliberate break: letting a reason bypass M4 fails both M4 cases.

## 9. Open issues / decisions
- Guests: `guestIds` empty, no guest name on the stay (the reservation holds the booker, personal data).
