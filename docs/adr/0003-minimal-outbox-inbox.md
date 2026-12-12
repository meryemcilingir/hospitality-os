# 0003. Minimal own outbox/inbox, additive event versioning

- Status: Accepted
- Date: 2026-12-12

## Context
Cross-module side effects must not be lost or duplicated, without a message broker (zero budget, single host). We also want to avoid building a messaging framework.

## Decision
- Per-module `outbox_messages` written in the same transaction as state changes.
- One `OutboxProcessor` background service: `FOR UPDATE SKIP LOCKED` polling + `LISTEN/NOTIFY` wake-up, exponential backoff with jitter, `Failed` after max attempts, admin replay/dismiss.
- Per-module `inbox_messages (event_id, consumer)` for idempotent consumption in the consumer's transaction.
- Event versioning: `schemaVersion` field, additive changes only; breaking change = new event type. No upcaster framework.
- Deliberately small scope (~500 lines), fully covered by failure-scenario tests.

## Consequences
- + Reliable at-least-once delivery with effectively-once processing; no extra infrastructure.
- + Fully explainable in an interview; failure modes are tested.
- − We own the code and its bugs; scope is frozen to the features above.
- − Not a fit for high-throughput cross-process messaging; a broker adapter can be added behind the same interfaces.

## Alternatives considered
- **MassTransit**: v9 moved to a commercial licence model; heavy for in-process use.
- **Wolverine**: capable and MIT-licensed, but adds a large framework surface; reconsider if requirements grow.
- **No outbox (publish after commit)**: loses events on crash.
- **Broker (RabbitMQ/Kafka)**: infrastructure cost and complexity without need.
