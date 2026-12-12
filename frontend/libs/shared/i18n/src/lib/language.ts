/** Languages written right to left (guest app: Arabic, frontend-architecture.md §7). */
export const RTL_LANGUAGES: readonly string[] = ['ar'];

/**
 * The language to start with: the user's saved choice, else the first supported browser language (by primary
 * subtag, `tr-TR` → `tr`), else the default.
 */
export function resolveInitialLanguage(
  saved: string | null,
  browserLanguages: readonly string[],
  available: readonly string[],
  defaultLanguage: string,
): string {
  if (saved && available.includes(saved)) {
    return saved;
  }

  for (const language of browserLanguages) {
    const primary = language.toLowerCase().split('-')[0] ?? '';
    if (available.includes(primary)) {
      return primary;
    }
  }

  return defaultLanguage;
}

export function directionOf(language: string): 'ltr' | 'rtl' {
  return RTL_LANGUAGES.includes(language) ? 'rtl' : 'ltr';
}
