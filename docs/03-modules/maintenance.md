# Maintenance Module

Status: In progress (task 2.3 done) · Schema: `maintenance` · Owner docs: `modules.md` row #9 · First release: v0.1 (basic)

## 1. Purpose
Source of truth for work orders and the **operational dimension** of every room (ADR-0005): out-of-order (OOO) and
out-of-service (OOS) periods with reason and dates. It does not own inventory numbers: Reservations reacts to its events
(M1–M3, M5). FrontDesk asks it synchronously whether a room can be checked into (M4).

## 2. Aggregates and key entities
| Entity | Invariants |
|---|---|
| **WorkOrder** | Room or free-text location; category `Hvac/Plumbing/Electrical/Furniture/Other`, priority `Low/Normal/High/Urgent`; `Open → Assigned` (supervisor, `workorders.assign`) `→ InProgress → Completed` by the assignee — or a supervisor acting for them (matrix: TEC ◐ own, MTS ●), else 403 `maintenance.not_your_work_order`. `OnHold`/`Cancelled` and photos come later (v0.2). **Completing a work order never returns the room to service** (owner, 2026-12-13): that is the explicit M5 step; the reminder to MTS is task 2.7. |
| **OperationalPeriod** | State `OutOfOrder`/`OutOfService` for the nights `[from, to)`. **OOO needs `to`** (≤ 730 nights; it reduces inventory); **OOS may be open-ended** (owner, 2026-12-13). Starts on or after the business date (422 `maintenance.period_in_past`). Periods of a room never overlap: checked in the handler (409 `maintenance.period_overlaps`) and guarded by `EXCLUDE USING gist (tenant_id =, room_id =, daterange(from_date, to_date, '[)') &&)` — an open end is an unbounded range. Optional link to a work order. **M5**: return to service on the business date ends the period there (a period that had not started ends at its start); once. |
| **MaintenanceBusinessDate** | Local copy of FrontDesk's business date (from `business-date-advanced`), else the property's local date. |

## 3. Features (vertical slices)
| Feature | Type | Endpoint | Permission | Rules | Release | Status |
|---|---|---|---|---|---|---|
| CreateWorkOrder | Command, idempotent | `POST /api/work-orders` `{roomId?, location?, category, priority, description}` | `workorders.create` | — | v0.1 | ☑ |
| ListWorkOrders | Query | `GET /api/work-orders` (open) | `workorders.assign` | — | v0.1 | ☑ |
| ListMyWorkOrders | Query | `GET /api/work-orders/mine` | `workorders.execute` | — | v0.1 | ☑ |
| AssignWorkOrder | Command | `PUT /api/work-orders/{id}/assignee` `{assigneeId}` | `workorders.assign` | — | v0.1 | ☑ |
| StartWorkOrder / CompleteWorkOrder | Command | `POST /api/work-orders/{id}/start`, `…/completion` | `workorders.execute` (+ own, resource check) | — | v0.1 | ☑ |
| ListOperationalPeriods | Query | `GET /api/maintenance/periods` (current and future) | `rooms.set-ooo` | — | v0.1 | ☑ |
| StartOperationalPeriod | Command, idempotent | `POST /api/maintenance/periods` `{roomId, state, from, to?, reason, workOrderId?}` | `rooms.set-ooo` | M1, M3 | v0.1 | ☑ |
| ReturnRoomToService | Command | `POST /api/maintenance/periods/{id}/return-to-service` | `rooms.set-ooo` | M5 | v0.1 | ☑ |

Flow F-3 says "technician marks 305 OOO"; the permission matrix gives `rooms.set-ooo` to GM and MTS only, so the
technician reports a work order and the supervisor sets the period (matrix wins).

## 4. Contracts exposed (`Maintenance.Contracts`)
- `IMaintenanceApi.GetOperationalStateAsync(property, room, businessDate)` → `InService`/`OutOfOrder`/`OutOfService` —
  FrontDesk's room readiness (M4, sync dependency FrontDesk → Maintenance, modules.md §3). Runs in the caller's unit of work.
- Integration events (below).

Sync dependencies: `PropertySetup.Contracts` (rooms, settings). Consumes FrontDesk's `business-date-advanced` (asynchronous).

## 5. Events
- Published (outbox `maintenance.outbox_messages`): `maintenance.work-order-created`, `work-order-completed`, `room-operational-status-changed` (with `periodId`, `workOrderId`; a start carries the period's state and dates, a return `InService` from the return date with `to` = the former end).
- Consumed: `frontdesk.business-date-advanced` → local business date.
- Effects in Reservations (consumer of `room-operational-status-changed`, see reservations.md): local `room_blocks`; OOO → `out_of_order` +1 per night (M1, reality wins); conflicts (M2) as `reservations.inventory-conflict-detected` with reason `RoomOutOfOrder` (critical) or `RoomOutOfService` (warning), `roomId` and the affected reservations; no new assignment in a blocked period (M3, 422 `reservations.room_out_of_service`; suggestions and extensions skip the room); return → the remaining OOO nights are given back (M5).

## 6. Realtime
None in 2.3 (board: Insights 2.5; notifications: 2.7).

## 7. Data
`maintenance.work_orders`, `operational_periods` (checks: state, range, OOO end; `EXCLUDE` constraint, `btree_gist` in schema `maintenance`), `business_dates`, outbox, inbox; RLS forced on all.

## 8. Tests
`HospitalityOS.Modules.Maintenance.Tests` (HTTP, Testcontainers):
- **M1/M5**: OOO for 3 nights → `out_of_order` 0,1,1,1,0; after night audit an early return gives back the 2 remaining nights, the past one stays; events `OutOfOrder`, `InService`.
- **M1/M2**: OOO over sold-out nights with an assigned reservation → one conflict `RoomOutOfOrder` with the room, the reservation and both nights; the segment shows `blockedBy: OutOfOrder` and stays on the room; after reassignment the flag is gone.
- **M2/M3**: open-ended OOS → conflict `RoomOutOfService`, inventory unchanged, a new assignment 422, suggestions skip the room.
- **M4** through the real port: OOS today → check-in refused even with a reason; after the return → 201.
- Periods: overlap 409 (also with an open end), past 422, OOO without end 400, adjacent periods allowed, raw overlapping insert → 23P01.
- Work orders: HK reports, MTS assigns, other technician 403, assignee starts and completes, the linked period stays open; REC reports but cannot set OOO.
- Isolation suite: B's work order and period in the routes, B's work order id in the body.

## 9. Open issues / decisions
- Assignees are not checked against Identity (as in Housekeeping); start/complete need the caller to be the assignee.
- Task 2.7: "return to service?" reminder when a linked work order is completed; warning for long open-ended OOS periods (owner).
- Housekeeping does not consume `room-operational-status-changed` yet (no effect defined in v0.1).
