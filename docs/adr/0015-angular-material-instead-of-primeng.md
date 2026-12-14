# 0015. Angular Material + CDK instead of PrimeNG

- Status: Accepted (owner, 2026-12-12)
- Date: 2026-12-12
- Supersedes: the component library part of Q2 (`open-questions.md`)

## Context
Q2 chose **PrimeNG (MIT)** with a custom theme, wrapped by `libs/shared/ui`. While setting up the frontend
foundation (task 0.12a) the installed package showed that this premise no longer holds:

- **PrimeNG 22** (July 2026) — the only line that supports Angular 22 — and its theme package `@primeuix/themes` ship
  under the **PrimeUI License**, a commercial licence. The free *Community License* is limited to organisations below
  revenue, headcount and funding thresholds, requires a **licence key** (a missing or invalid key shows a notice),
  must be **renewed every year**, and forbids reverse engineering and redistribution "as a component library or
  development tool".
- The last MIT line is **PrimeNG 21**, which supports Angular 21 only (`@angular/core ^21`).

This conflicts with three project constraints: the stack requires the latest stable Angular; the project is meant to
become a commercial product (CLAUDE.md §1), so a licence that is free only below thresholds is a future cost and a
renewal obligation; and the repository is public and source-available (ADR-0011), so a licence key could not live in
it and every CI run, Docker build and clone would need a secret just to render the UI without a notice.

## Decision
- The component library is **Angular Material + CDK** (`@angular/material`, `@angular/cdk`, MIT, by the Angular team),
  versioned with Angular itself.
- `libs/shared/ui` stays the only entry point: it re-exports the Material building blocks the apps may use
  (`material.ts`) and sets app-wide defaults (`provideUi()`). A lint rule forbids `@angular/material` imports outside
  `libs/shared/ui`; `@angular/cdk` (behaviour primitives: overlay, a11y, virtual scroll, drag and drop) may be used
  anywhere.
- **Theming uses only the Material 3 token system:** the Sass theme API (`mat.theme`, `mat.theme-overrides` and the
  per-component `*-overrides` mixins) and the `--mat-sys-*` CSS variables it emits. Our design tokens (task 0.12b:
  semantic colours, light/dark, tenant accent) are CSS variables that feed those system variables.
- **No `::ng-deep`, no `ViewEncapsulation.None` to restyle Material, and no CSS that targets Material's internal
  classes or DOM structure** (`.mat-mdc-*`, `.mdc-*`). If a token or override mixin does not cover a need, we compose
  our own component in `libs/shared/ui` (with CDK) instead of patching Material's internals.
- Tailwind CSS stays for layout and utilities around components (Q3), never to restyle a component's inside.
- Until 0.12b the theme is deliberately neutral (system font stack, greyscale primary, light only). Since 0.12b the
  `--mat-sys-*` variables point at the design tokens (`libs/shared/design-tokens`), see frontend-architecture.md §6.

## Consequences
- + MIT, no licence key, no thresholds; upgrades track Angular releases (same team, same day).
- + Token-based theming matches our CSS-variable design tokens; dark mode and the tenant accent become variable
  changes, not rebuilt styles.
- + Strong accessibility baseline (CDK a11y, focus management, ARIA) for the axe checks of task 2.12.
- − Fewer data-heavy components than PrimeNG: no scheduler, tree table or advanced filters. The room board and the
  availability calendar were custom components anyway; tables use `mat-table` + CDK virtual scroll; anything else is
  built in `libs/shared/ui`.
- − Material's visual language is recognisable; distinctiveness comes from our tokens (0.12b), within what the token
  system allows.
- Follow-up: Q2 marked as superseded; CLAUDE.md stack table updated; `frontend-architecture.md` §2 and §6 updated.

## Alternatives considered
- **PrimeNG 22 under the Community License** — free today, but key management in a public repo and CI, yearly
  renewal, distribution restrictions and a paid licence once the product outgrows the thresholds.
- **Angular 21 + PrimeNG 21 (MIT)** — breaks "latest stable Angular" and pins us to a line that receives no further
  MIT updates.
- **Spartan UI (MIT, Tailwind-based headless components)** — attractive styling model, but younger and with fewer
  data-heavy components; we would build more ourselves earlier.
