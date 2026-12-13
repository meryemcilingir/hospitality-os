# Housekeeping Module

Status: In progress (task 2.1 done) · Schema: `housekeeping` · Owner docs: `modules.md` row #8 · First release: v0.1

## 1. Purpose
Source of truth for the **cleanliness dimension** of every room (ADR-0005), cleaning tasks, assignments and inspections.
It does not own guest requests (GuestServices, v0.2) or occupancy (FrontDesk): it learns about stays from FrontDesk's
events and answers FrontDesk's synchronous readiness query (F1).

## 2. Aggregates and key entities
| Entity | Invariants |
|---|---|
| **RoomCleanliness** (one row per room, key `tenant_id, room_id`) | **H2**: `Dirty → Cleaning → Clean → Inspected`; any state → `Dirty`. A forbidden step answers 422 `housekeeping.invalid_cleanliness_transition`. `xmin`: two concurrent changes of one room — the second answers 409. A room without a row is *unknown* (no readiness warning). A new room (`property.room-changed`) starts `Clean`; the dev seed sets every template room `Clean` (owner, 2026-12-13). |
| **CleaningTask** | Types `Departure`/`Stayover`/`TouchUp`/`Request`; status `Open → Assigned → InProgress → Completed` (`Cancelled` for tasks that never started; `Deferred` is DND, v0.2). **H1**: one departure task per stay and room it leaves — unique partial index `ux_cleaning_tasks_departure (tenant_id, stay_id, room_id) WHERE type = 'Departure'` (a room move cleans the old room, check-out the last one). One stayover per stay and business date: `ux_cleaning_tasks_stayover`. **H3**: only the assignee starts and completes (403 `housekeeping.not_your_task`); a claim takes an unassigned open task, two concurrent claims serialise on `xmin` — the first wins, the second answers 409 `housekeeping.task_already_claimed`; a supervisor assigns and reassigns tasks that have not started (422 `housekeeping.task_not_assignable` afterwards). |
| **Inspection** | One per task (unique index); only for a completed task whose room is still `Clean`. Passed → room `Inspected`; failed → room `Dirty` and a `TouchUp` task assigned to the same housekeeper with the inspector's notes (owner, 2026-12-13). |
| **InHouseStay** (local copy) | Kept from `stay-checked-in` / `-room-moved` / `-extended` / `-checked-out` (Housekeeping may not call FrontDesk): room, expected departure, VIP flag. Input of stayovers and of the VIP bonus. |

**Priority (v0.1, release-scope.md "simple priority")**: departure 50, touch-up 40, request 30, stayover 20, +20 for a VIP
stay; lists sort by score, then age. Deterministic from stored inputs (H5 in full is v1.0). "Arrival today" joins the score
with the task list in 2.2 (owner, 2026-12-13: it needs the room assignments, and Reservations has no unassignment event yet).

**Due by**: the property's check-in time on the task's business date (local time → UTC).

## 3. Features (vertical slices)
| Feature | Type | Endpoint | Permission | Rules | Release | Status |
|---|---|---|---|---|---|---|
| ListRoomCleanliness | Query | `GET /api/housekeeping/rooms` | `hk.board.view` | H2 | v0.1 | ☑ |
| ListCleaningTasks | Query | `GET /api/housekeeping/tasks` (active + completed awaiting inspection) | `hk.tasks.assign` | H3 | v0.1 | ☑ |
| ListMyCleaningTasks | Query | `GET /api/housekeeping/tasks/mine` (mine + claimable) | `hk.tasks.execute` | H3 | v0.1 | ☑ |
| ClaimCleaningTask | Command | `POST /api/housekeeping/tasks/{id}/claim` | `hk.tasks.execute` | H3 | v0.1 | ☑ |
| AssignCleaningTask | Command | `PUT /api/housekeeping/tasks/{id}/assignee` `{assigneeId}` | `hk.tasks.assign` | H3 | v0.1 | ☑ |
| StartCleaningTask | Command | `POST /api/housekeeping/tasks/{id}/start` | `hk.tasks.execute` | H2, H3 | v0.1 | ☑ |
| CompleteCleaningTask | Command | `POST /api/housekeeping/tasks/{id}/completion` | `hk.tasks.execute` | H2, H3 | v0.1 | ☑ |
| InspectCleaningTask | Command | `POST /api/housekeeping/tasks/{id}/inspection` `{result, notes?}` | `hk.tasks.inspect` | H2 | v0.1 | ☑ |

`awaitingInspection` in a task answers whether the property requires inspection (`PropertySettingsInfo.InspectionRequired`,
added additively to PropertySetup's contract) and the completed task's room is still `Clean` and not inspected. Inspection is
never a check-in condition: F1 accepts `Clean` and `Inspected`.

## 4. Contracts exposed (`Housekeeping.Contracts`)
- `IHousekeepingApi.GetCleanlinessAsync(property, room)` → `RoomCleanlinessState?` — FrontDesk's room readiness (F1, sync
  dependency FrontDesk → Housekeeping, modules.md §3). Runs in the caller's unit of work.
- Integration events (below).

Sync dependencies: `PropertySetup.Contracts` (rooms, settings). Consumes FrontDesk's and PropertySetup's events (asynchronous).

## 5. Events
- Published (outbox `housekeeping.outbox_messages`): `housekeeping.cleaning-task-created`, `cleaning-task-assigned` (with `roomId`), `cleaning-task-completed` (`durationMinutes` start → completion), `room-cleanliness-changed`.
- Consumed (inbox `housekeeping.inbox_messages`):
  - `frontdesk.stay-checked-out` → **H1**: room `Dirty`, one departure task (skipped when one exists; the unique index refuses a concurrent duplicate), not-started stayovers of the stay cancelled, in-house copy removed.
  - `frontdesk.stay-room-moved` → old room `Dirty` + departure clean; the stay's not-started stayover follows it to the new room.
  - `frontdesk.business-date-advanced` → **stayovers, generated daily** (owner, 2026-12-13): one per in-house stay whose expected departure is after the new date; the room becomes `Dirty`; not-started stayovers of earlier dates are cancelled as superseded.
  - `frontdesk.stay-checked-in`, `frontdesk.stay-extended` → in-house copy.
  - `property.room-changed` → a room Housekeeping does not know yet starts `Clean`.

## 6. Realtime
None in 2.1. The room board (Insights, 2.5) pushes cleanliness changes; "my tasks" pushes follow with the task list (2.2).

## 7. Data
`housekeeping.room_cleanliness`, `cleaning_tasks` (unique partial indexes above), `inspections` (unique per task),
`in_house_stays`, outbox, inbox; RLS forced on all. Migration: `dotnet ef migrations add <Name> --project src/Modules/Housekeeping/HospitalityOS.Modules.Housekeeping --startup-project src/Modules/Housekeeping/HospitalityOS.Modules.Housekeeping --output-dir Infrastructure/Migrations`.

## 8. Tests
`HospitalityOS.Modules.Housekeeping.Tests` (HTTP, Testcontainers, stays checked in and out through FrontDesk):
- **H1**: check-out → room `Dirty`, exactly one departure task (VIP priority 70), one `cleaning-task-created`; a second departure task for the stay is refused by `ux_cleaning_tasks_departure`.
- **H2**: claim → start (`Cleaning`) → complete (`Clean`, awaiting inspection) → inspect (`Inspected`); complete before start, inspection before completion and a second inspection are refused; events `Dirty, Cleaning, Clean, Inspected`. Failed inspection → `Dirty` + touch-up assigned to the same housekeeper.
- **H3**: 10 parallel claims → exactly one 200, one `cleaning-task-assigned`; only the assignee starts; a supervisor reassigns until the task starts; a housekeeper can neither assign nor list all tasks (403).
- **F1** through the real port: check-in into the dirty room → 422 `frontdesk.room_not_ready`; after the clean → 201.
- Stayovers: night audit → one stayover for the stay that does not leave, room `Dirty`; a second one for the same date is refused by the index. Room move → old room `Dirty` + departure clean. A room created through PropertySetup starts `Clean`.
- Isolation suite: B's cleaning task in the routes.

## 9. Open issues / decisions
- The assignee of `PUT …/assignee` is not checked against Identity (Housekeeping → Identity is not in the sync graph): an unknown id cannot act, since start/complete need the caller to be the assignee with `hk.tasks.execute` in this property. The supervisor UI (2.2) picks assignees from the staff list.
- DND deferral (H4), request tasks and the full priority score (H5) follow in v0.2/v1.0 (release-scope.md).
