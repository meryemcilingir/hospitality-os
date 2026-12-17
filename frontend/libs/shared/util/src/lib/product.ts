/**
 * The user-visible product name — the frontend's single source. The name is not final (ADR-0019 chose a working name):
 * a rename changes this line only. `tools/product-name/check-product-name.mjs` (part of `nx lint shared-util`) fails
 * when the literal appears anywhere else under `apps/` or `libs/`. The internal code name (HospitalityOS, `hos`) is
 * not the product name and never reaches the UI.
 */
export const PRODUCT_NAME = 'Cortile';

/** Browser tab title: the product name alone, or `<name> — <page>` for a page that has a title of its own. */
export function productTitle(pageTitle?: string): string {
  return pageTitle ? `${PRODUCT_NAME} — ${pageTitle}` : PRODUCT_NAME;
}
