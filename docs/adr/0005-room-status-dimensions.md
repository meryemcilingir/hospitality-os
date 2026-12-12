# 0005. Room status as four independently owned dimensions

- Status: Accepted
- Date: 2026-12-12

## Context
A single `RoomStatus` enum (e.g. `VacantDirty`, `OccupiedClean`, `OOO`…) mixes concerns owned by different departments, explodes combinatorially, and forces one module to write state that another module is the authority for.

## Decision
Model four independent dimensions, each owned by the authoritative module:

| Dimension | Values | Owner |
|---|---|---|
| Occupancy | Vacant / Occupied (+ DueIn / DueOut flags) | FrontDesk |
| Cleanliness | Dirty / Cleaning / Clean / Inspected | Housekeeping |
| Operational | InService / OutOfOrder / OutOfService | Maintenance |
| Privacy | None / DoNotDisturb / MakeUpRoom | GuestServices |

The Live Room Board (Insights) composes them via events into a read model.

## Consequences
- + Each module writes only its own state; clear ownership and simpler rules.
- + Any combination is representable (Occupied + Dirty + DND + InService).
- + Strong bounded-context example for the portfolio.
- − The board is eventually consistent (sub-second in practice); decisions that need certainty (check-in on an OOO room) query the owner synchronously (rule M4).

## Alternatives considered
- **Single enum**: simple at first, wrong ownership, combinatorial growth.
- **One "Rooms" module owning all status**: becomes a god module that every department writes to.
