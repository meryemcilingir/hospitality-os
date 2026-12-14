# shared-design-tokens

Design tokens of HospitalityOS (task 0.12b). Source of truth: `docs/design/design-tokens.md`.

- `src/styles/design-tokens.css` — CSS variables, light (`:root`) and dark (`[data-theme="dark"]`); the tenant accent
  reads the runtime `--tenant-*` properties with the neutral defaults as fallback.
- `src/styles/tailwind-theme.css` — Tailwind v4 `@theme inline` mapping to `hos-*` utilities; Tailwind's default
  palette, type scale, radii and shadows are removed.
- `src/styles/base.css` — base layer, `.brand-wordmark`, `.data-text`, `.status-inline`, `.critical-status`, icon
  styles for `hos-icon`, touch targets and reduced motion.
- `src/styles/fonts.css` — self-hosted fonts (Q16).
- `ThemeService` / `provideTheme()` — light/dark (stored choice, else system preference) and the contrast-checked
  tenant accent (`setTenantAccent`).

An app lists `fonts.css` and `libs/shared/ui/src/styles/theme.scss` in its `styles` and imports, after `tailwindcss`,
`design-tokens.css`, `tailwind-theme.css` and `base.css` in its `styles.css` (see `apps/staff`).
