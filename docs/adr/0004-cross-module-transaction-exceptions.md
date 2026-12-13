# 0004. Eventual consistency by default, two transactional exceptions

- Status: Superseded by [ADR-0016](0016-stay-lifecycle-operations-are-atomic.md) (2026-12-13)
- Date: 2026-12-12

## Context
Modules share one database, so a cross-module transaction is technically easy — and couples modules silently. Some operations, however, have invariants spanning two modules where a compensation flow would be fragile and confusing.

## Decision
- Default: one command = one module's transaction; cross-module effects via outbox events.
- Exceptions (atomic across two modules via a shared connection/transaction, through contract methods):
  1. **CheckOut** (FrontDesk + Billing): closing the folio and checking out the stay (rule F6).
  2. **MoveRoom** (FrontDesk + Reservations): ending/starting assignment segments and moving the stay (rule F5).
- Orchestrated processes (Night Audit, Concierge, Automation, Simulation) call public commands as separate, idempotent, resumable steps.
- Adding an exception requires a new ADR.

## Consequences
- + Money and room occupancy can never disagree at check-out or room move.
- + The exception list is explicit and reviewable.
- − Those two modules are coupled at the transaction level; extraction would require a saga for these operations.

## Alternatives considered
- **Sagas with compensation for check-out/room move**: more moving parts, transient inconsistent states visible to staff.
- **Allow cross-module transactions freely**: erodes boundaries.
- **Merge FrontDesk and Billing**: blurs a clean money boundary; Billing serves other modules too.
