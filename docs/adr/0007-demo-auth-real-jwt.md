# 0007. Demo role switching issues real JWTs

- Status: Accepted
- Date: 2026-12-12

## Context
The demo needs one-click role switching without passwords. A separate demo authentication path would bypass — and therefore fail to demonstrate — the real authorization system, and would be a security risk if it leaked into production.

## Decision
- A demo session token is bound to the visitor's sandbox tenant.
- `POST /api/demo/sandboxes/{id}/switch-role` issues a **real staff JWT** (or guest access token) for a seeded demo user of that sandbox.
- The endpoint is registered only when demo mode is enabled and rejects non-demo tenants (rule T6); both are tested.

## Consequences
- + Visitors experience real RBAC (e.g. a housekeeper genuinely cannot see folios).
- + No parallel auth code path to secure.
- − Requires careful configuration separation between demo and production deployments (tested at startup).

## Alternatives considered
- **Separate demo auth that impersonates roles in the UI only**: fake; shows nothing about security.
- **Shared demo passwords on the login page**: friction, and passwords for every role.
