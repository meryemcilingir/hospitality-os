# shared-ui

Design system entry point (ADR-0015): Angular Material re-exports (`material.ts`; the only place allowed to import
`@angular/material`), app-wide defaults (`provideUi()`), the Material theme (`src/styles/theme.scss`: `--mat-sys-*` and component tokens pointed at the design tokens of
`@hos/shared/design-tokens`) and shared presentational components (`hos-icon`, `hos-theme-toggle`,
`hos-connection-status`, `hos-empty-state`). Components use `hos-*` Tailwind utilities or `var(--…)` tokens, never
hex values or Tailwind's default palette (which is removed).
