# shared-ui

Design system entry point (ADR-0015): Angular Material re-exports (`material.ts`; the only place allowed to import
`@angular/material`), app-wide defaults (`provideUi()`), the theme (`src/styles/theme.scss`, neutral until 0.12b) and
shared presentational components (`hos-connection-status`, `hos-empty-state`).
