# <Module name> Module

Status: Not started | In progress | Done (vX.Y) · Schema: `<schema>` · Owner docs: `modules.md` row #N

## 1. Purpose
One paragraph: what this module is the source of truth for, and what it explicitly is not.

## 2. Aggregates and key entities
For each aggregate: responsibility, invariants (link rule IDs), state machine diagram if any.

## 3. Features (vertical slices)
| Feature | Type | Endpoint | Permission | Rules | Release | Status |
|---|---|---|---|---|---|---|
| CreateX | Command | `POST /api/x` | `x.create` | R1, R2 | v0.1 | ☐ |

## 4. Contracts exposed (`<Module>.Contracts`)
- Queries:
- Commands (only for orchestrators / transactional exceptions):

## 5. Events
- Published: (link to catalog rows)
- Consumed: event → handler → effect

## 6. Realtime
Groups and messages pushed by this module's consumers.

## 7. Data
Tables, important indexes/constraints, RLS notes.

## 8. Tests
Key integration/concurrency tests and the rules they cover.

## 9. Open issues / decisions
Link to open questions or proposed ADRs.
