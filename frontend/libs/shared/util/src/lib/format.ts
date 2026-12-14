/**
 * Display formatting (frontend-architecture.md §7): dates and times in the **property's** time zone, money in its
 * currency, both in the user's language. Pure functions on top of `Intl`; amounts stay strings (no float rounding).
 */

/** UI language → formatting locale: day-month-year and the 24-hour clock for English, as hotels in Europe expect. */
const LOCALES: Readonly<Record<string, string>> = { en: 'en-GB', tr: 'tr-TR', de: 'de-DE', ru: 'ru-RU', ar: 'ar' };

export function localeOf(language: string): string {
  return LOCALES[language] ?? language;
}

/** A calendar date (`yyyy-mm-dd`, e.g. a business date): `12 Dec 2026`. Time zone independent. */
export function formatDate(isoDate: string, language: string, options?: { weekday?: boolean; year?: boolean }): string {
  const [year, month, day] = isoDate.split('-').map(Number);
  if (!year || !month || !day) {
    return isoDate;
  }
  return new Intl.DateTimeFormat(localeOf(language), {
    day: 'numeric',
    month: 'short',
    year: options?.year === false ? undefined : 'numeric',
    weekday: options?.weekday ? 'short' : undefined,
    timeZone: 'UTC',
  }).format(Date.UTC(year, month - 1, day));
}

/** Hours and minutes of an instant in a time zone (`undefined` = the browser's): `14:52`. */
export function formatTime(instant: Date | string | number, language: string, timeZone?: string | null): string {
  return new Intl.DateTimeFormat(localeOf(language), {
    hour: '2-digit',
    minute: '2-digit',
    hourCycle: 'h23',
    timeZone: timeZone ?? undefined,
  }).format(new Date(instant));
}

/** The calendar date (`yyyy-mm-dd`) of an instant in a time zone. */
export function isoDateIn(instant: Date | string | number, timeZone?: string | null): string {
  const parts = new Intl.DateTimeFormat('en-CA', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    timeZone: timeZone ?? undefined,
  }).formatToParts(new Date(instant));
  const part = (type: string) => parts.find((item) => item.type === type)?.value ?? '';
  return `${part('year')}-${part('month')}-${part('day')}`;
}

/** Number of nights between two calendar dates. */
export function nightsBetween(from: string, to: string): number {
  return Math.round((Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / 86_400_000);
}

/** Money with its ISO code, two decimals: `EUR 142.00` (en), `EUR 142,00` (tr). The amount stays a decimal string. */
export function formatMoney(amount: string, currency: string, language: string): string {
  return new Intl.NumberFormat(localeOf(language), {
    style: 'currency',
    currency,
    currencyDisplay: 'code',
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(amount as unknown as number);
}

/** A percentage with one decimal: `75.0%`. */
export function formatPercent(value: number, language: string): string {
  return new Intl.NumberFormat(localeOf(language), {
    style: 'percent',
    minimumFractionDigits: 1,
    maximumFractionDigits: 1,
  }).format(value / 100);
}
