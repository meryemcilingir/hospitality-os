# 0017. Subset the icon font at build time with HarfBuzz

- Status: Accepted
- Date: 2026-12-15

## Context
The staff app renders Material Symbols Outlined (self-hosted, Q16) through ligatures. The variable font with the FILL
and wght axes is 1.1 MB — the largest download of the first screen — while the app uses about a hundred icons
(performance-measurements.md §2). A hand-kept subset would go stale with every new icon. Text-based subsetters keep
every ligature spelled with the kept letters, i.e. all ~3,800 icons.

## Decision
- A build step (`frontend/tools/icon-font/subset-icon-font.mjs`, Nx target `staff:icon-font`, a dependency of `build`
  and `serve`) scans the app and library sources for quoted words, keeps those the font shapes into a single icon glyph,
  and writes a subset with only those ligatures, their letters and both variation axes to
  `libs/shared/design-tokens/src/generated/` (git-ignored). A new icon is picked up by the next build; nothing to list.
- Tools (devDependencies, owner approved 2026-12-15): **harfbuzzjs** (HarfBuzz compiled to WebAssembly, MIT) for
  shaping and subsetting with layout closure switched off, **wawoff2** (MIT) for WOFF2. Pure Node: no Python in CI or
  in the web image's build stage.
- The step checks its result (every kept icon still shapes into one glyph, an unused one does not, FILL and wght
  remain) and fails the build above **100 kB**. The initial JS budget is an error at **500 kB**.

## Consequences
- + Icon font ≈ 25 kB instead of 1.1 MB; it grows only with icons the code uses.
- + Budgets for JS and the font are enforced by every CI build and the Docker image build.
- − An icon name built at runtime from pieces (not a literal anywhere in the sources) would be missing from the subset.
  Guarded by the compiler (amendment 2026-12-15, below), not by convention.
- − Two build-time dependencies to keep up to date.

## Alternatives considered
- **fontTools + brotli (Python, MIT):** the reference tool, but adds Python to CI, the web image and developer machines.
- **subset-font (npm):** text-only subsetting keeps every ligature, so the font stays large unless icons switch from
  names to code points.
- **Google Fonts `icon_names`:** a third-party request at runtime; self-hosting was decided in Q16.

## Amendment 2026-12-15: icon names are a type
The scan finds only literals, and a missing icon broke nothing — it rendered as an empty box at runtime. Now:
- `IconName` (`libs/shared/design-tokens/src/lib/icon-name.generated.ts`, checked in) is the union of every icon in the
  installed font, read from its glyph names (canonical names only; aliases such as `book_online` → `mobile_ticket` are
  not accepted). `hos-icon`'s `name` and every icon map or helper are typed with it, so a misspelt name or one built
  from pieces (`'arrow_' + side` is a `string`) is a compile error. A value of type `IconName` can only come from a
  literal in the sources, which the scan keeps.
- Lint forbids the escape hatches: casting to `IconName` (`no-restricted-syntax`) and `$any()` in templates.
- The icon-font step fails when the type no longer matches the installed font (after an upgrade, run
  `node tools/icon-font/subset-icon-font.mjs --write-names`); the scan skips `*.generated.ts`.
