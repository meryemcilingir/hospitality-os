# Realtime (SignalR)

## 1. Principle: events are hints, the API is the truth

A SignalR message tells a client *that* something changed and carries enough data to update the screen optimistically. The REST API remains the source of truth. After any reconnect or gap, the client re-fetches state. This keeps clients correct on flaky hotel Wi-Fi and mobile networks.

## 2. Hubs

| Hub | Clients | Auth |
|---|---|---|
| `OperationsHub` (`/hubs/ops`) | Staff app | Staff JWT (via `access_token` query string for WebSockets) |
| `GuestHub` (`/hubs/guest`) | Guest PWA | Guest access token |

Hubs are **server → client only** for business data. Clients never send business commands over SignalR; they use REST (validation, idempotency, permissions in one place).

## 3. Groups

Built on the server from claims at connection time (T3). Clients cannot join arbitrary groups.

| Group | Members | Examples of messages |
|---|---|---|
| `t:{tid}:p:{pid}` | All staff of a property with `timeline.view` | Ops Timeline entries |
| `t:{tid}:p:{pid}:d:{department}` | Staff of a department | New HK task, new work order, KDS ticket |
| `t:{tid}:p:{pid}:board` | Users with `hk.board.view` | Room board cell changes |
| `t:{tid}:p:{pid}:u:{userId}` | One user (all devices) | Assignment to me, notification |
| `t:{tid}:p:{pid}:stay:{stayId}` | Guest devices of a stay | Order status, request status, concierge replies |

Group membership is re-evaluated on reconnect (role changes take effect then; revocations also force-disconnect via a `UserAccessChanged` event).

## 4. Message shape

```json
{
  "type": "housekeeping.room-cleanliness-changed",
  "sequence": 184223,
  "occurredAt": "2026-12-12T09:31:02Z",
  "correlationId": "…",
  "data": { "roomId": "…", "state": "Clean" }
}
```
`sequence` comes from the outbox sequence (monotonic across the database, not per stream). It orders messages and enables incremental catch-up; it is **not** used to detect gaps within a stream — gaps are handled by resyncing on reconnect.

## 5. Resync protocol

1. Client stores `lastSequence` per stream (board, my tasks, timeline…).
2. On reconnect (`onreconnected`) the client calls the stream's REST endpoint (e.g. `GET /api/insights/room-board`) and replaces its state.
3. Timeline supports `GET /api/insights/timeline?afterSequence=…` for incremental catch-up (bounded; falls back to full reload if too old).
4. UI shows a subtle "Reconnecting…" / "Synced" indicator — this is also visible polish in the demo.

## 6. Delivery pipeline

```
Commit (state + outbox) → OutboxProcessor → consumer(s) update read models
                                        → RealtimeNotifier → IHubContext.Clients.Group(...)
```
Realtime notifications are sent **after** read models are updated, so a client that refetches on receipt sees the new state.

## 7. Scale-out (designed, not implemented)

Single instance in all v0.x releases. For multiple instances: Redis backplane (`AddStackExchangeRedis`) and sticky sessions or Azure SignalR-like service. Nothing in the design depends on in-memory connection state beyond the hub itself.

## 8. Testing
- Integration test with two `HubConnection`s from different tenants: tenant B never receives tenant A messages.
- Reconnect test: drop connection, publish events, reconnect → client state equals server state.
