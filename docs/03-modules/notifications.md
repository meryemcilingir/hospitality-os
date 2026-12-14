# Notifications Module

Status: In progress (task 2.7, v0.1 basic) · Schema: `notifications` · Owner docs: `modules.md` row #14

## 1. Purpose
In-app notifications for staff: the bell and its panel (task 2.7). Built only from other modules' integration events;
Notifications owns no business state and decides nothing — it tells the right people. Email delivery, shift handover and
preferences come with v0.2.

## 2. Aggregates and key entities
| Entity | Invariants |
|---|---|
| **Notification** | One staff member (`recipient_id`) in one property; `kind` + `parameters` (text parameters such as room number, dates, counts — **no personal data**: the client builds the sentence in the user's language from `notifications.kind.<kind>`), `severity` (`critical`/`warning`/`info`, colour = meaning), `link` (staff app route), `source_event_id`, `created_at`, `read_at`. One per source event and recipient (unique index; the inbox already makes consumers idempotent). Only the recipient reads or marks it. |

**Recipients by permission (owner, 2026-12-15):** whoever the permission matrix allows to act — resolved through
`IIdentityApi.ListWithPermissionAsync` in the event's tenant and property (sync dependency Notifications → Identity), or a
single user named by the event (an assignee).

| Event | Kind | Recipients | Severity | Link |
|---|---|---|---|---|
| `housekeeping.cleaning-task-assigned` (not a self-claim) | `task-assigned` | the assignee | info | `/housekeeping/my-tasks` |
| `maintenance.work-order-assigned` | `work-order-assigned` | the assignee | info | `/maintenance/work-orders/{id}` |
| `reservations.inventory-conflict-detected` (with reservations) | `conflict` | `reservations.assign-room` (GM, FDM, REC) | critical (OOO) / warning | first affected reservation |
| `housekeeping.room-cleanliness-changed` with `readyForArrival` | `room-ready` | `stays.check-in` | info | `/front-desk` |
| `maintenance.work-order-completed` with `openPeriodId` (roadmap note 2.7 a) | `return-to-service` | `rooms.set-ooo` (GM, MTS) | warning | `/maintenance/rooms` |
| `maintenance.room-out-of-service-prolonged` (note 2.7 b) | `oos-prolonged` | `rooms.set-ooo` | warning | `/maintenance/rooms` |

## 3. Features (vertical slices)
| Feature | Type | Endpoint | Permission | Rules | Release | Status |
|---|---|---|---|---|---|---|
| ListMyNotifications | Query | `GET /api/notifications` → `{unread, items[30]}` newest first, own only, selected property | `notifications.view` | — | v0.1 | ☑ |
| MarkNotificationRead | Command | `POST /api/notifications/{id}/read` (someone else's → 404, not revealed) | `notifications.view` | — | v0.1 | ☑ |
| MarkAllNotificationsRead | Command | `POST /api/notifications/read` | `notifications.view` | — | v0.1 | ☑ |

`notifications.view` is a new permission held by every staff role of a tenant (security-and-authorization.md §4).

## 4. Contracts exposed (`Notifications.Contracts`)
- `NotificationsMessageTypes.Created` (realtime message type). No queries or commands yet; handover events follow in v0.2.

Sync dependencies: `Identity.Contracts` (recipients), `PropertySetup.Contracts` (room numbers). Consumes events of
Reservations, Housekeeping and Maintenance (asynchronous).

## 5. Events
- Published: none in v0.1 (`notifications.handover-posted` is v0.2).
- Consumed (inbox `notifications.inbox_messages`): see the table in §2.

## 6. Realtime
`notifications.created` `{id, kind}` to the recipient's user group (`t:…:p:…:u:{userId}`), after the commit. The bell
reloads through the API and announces the arrival politely (`aria-live`).

## 7. Data
`notifications.notifications` (index `(tenant_id, property_id, recipient_id, created_at)`; unique
`(tenant_id, source_event_id, recipient_id)`; `parameters` jsonb), inbox; RLS forced. Retention follows with the
platform maintenance jobs (v0.2).

## 8. Tests
`HospitalityOS.Modules.Notifications.Tests` (HTTP, Testcontainers): an out-of-order conflict notifies REC, FDM and GM
(critical, room number, link to the reservation) but not HK or MTS; an assignment notifies the assignee, a self-claim
does not; only the recipient can mark a notification read (404 for a colleague, who sees none); an inspected room with
an arrival today tells the front desk (and a merely clean room does not, inspection being required); completing the work
order of a blocked room asks the supervisors; "mark all" clears the bell. Isolation suite: B's notification in the routes.

## 9. Open issues / decisions
- Email delivery, per-user preferences, handover notes: v0.2.
- Retention of old notifications: with the maintenance jobs (v0.2).
