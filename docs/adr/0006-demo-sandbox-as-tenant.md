# 0006. Public demo sandboxes are cloned temporary tenants

- Status: Accepted
- Date: 2026-12-12

## Context
Reviewers must be able to try everything without signing up, without seeing each other's changes, and without affecting real customers. Building a separate "demo mode" infrastructure would duplicate the system.

## Decision
- Each visitor gets a temporary tenant (`IsDemo = true`, 3 h TTL) cloned from a template tenant with set-based SQL and id remapping (< 2 s), with dates shifted so "today" is a realistic operating day.
- A sibling demo tenant is created for the Tenant Isolation Playground.
- Limits: per-IP rate limit, global cap on active sandboxes, cleanup job.
- Demo tenants always use the simulated AI provider and never send external email.

## Consequences
- + Reuses multi-tenancy itself; every demo session proves isolation.
- + No shared demo state; "reset" is just a new sandbox.
- − Cloning must be fast and maintained as the schema grows (covered by a test that clones and validates counts and timing).
- − Database growth under abuse; mitigated by caps and TTL.

## Alternatives considered
- **One shared demo tenant reset nightly**: visitors interfere with each other; data looks vandalised.
- **Frontend-only mock demo**: does not demonstrate the backend, which is the point.
