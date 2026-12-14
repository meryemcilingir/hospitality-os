# Definition of Done

A task is done when all applicable items hold.

## Code
- [ ] Implemented as a vertical slice inside the owning module; no boundary violations (architecture tests green).
- [ ] Every new endpoint declares a permission and is covered by the tenant isolation suite.
- [ ] Commands touching money/inventory/orders accept `Idempotency-Key`.
- [ ] Integration events written via outbox; consumers idempotent.
- [ ] No PII in logs; audit entries for privileged changes.
- [ ] Build has zero warnings; formatting checks pass.

## Tests
- [ ] Unit tests for non-trivial domain logic.
- [ ] Integration tests through HTTP for the feature's happy path and main failure paths.
- [ ] Rules touched (IDs) have tests named after them; concurrency rules have parallel tests.
- [ ] E2E updated if a key flow changed.

## UI (if applicable)
- [ ] Loading, empty, error and (where relevant) offline/reconnecting states.
- [ ] Works at 360 px (floor-staff and guest screens) and desktop.
- [ ] Light and dark mode; keyboard accessible; no axe violations of severity "serious" or higher — new screens are added to `staff-e2e/src/accessibility.spec.ts` (light/dark × 1440/360 px), which fails CI otherwise.
- [ ] All text translated (EN + TR; guest languages for guest app).
- [ ] Live updates verified when the screen shows shared state.

## Docs
- [ ] Module doc updated; event catalog, permission matrix, business rules updated if changed.
- [ ] ADR added if a decision was made or changed.
- [ ] Roadmap task status updated.

## Release (per release only)
- [ ] All release-scope items done; non-done items moved to "planned" in README.
- [ ] README, landing, GIFs/video refreshed (Playwright recordings).
- [ ] CHANGELOG and tag.
- [ ] One technical article published.
