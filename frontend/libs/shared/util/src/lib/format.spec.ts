import { formatDate, formatMoney, formatPercent, formatTime, isoDateIn, nightsBetween } from './format';

describe('format', () => {
  it('dates_and_times_follow_the_language_and_the_property_time_zone', () => {
    expect(formatDate('2026-12-12', 'en')).toBe('12 Dec 2026');
    expect(formatDate('2026-12-12', 'tr')).toBe('12 Ara 2026');
    // 11:52 UTC is 14:52 in Istanbul, whatever the browser's zone.
    expect(formatTime('2026-12-12T11:52:00Z', 'en', 'Europe/Istanbul')).toBe('14:52');
    expect(isoDateIn('2026-12-12T22:30:00Z', 'Europe/Istanbul')).toBe('2026-12-13');
    expect(nightsBetween('2026-12-10', '2026-12-16')).toBe(6);
  });

  it('money_keeps_the_currency_code_and_percent_one_decimal', () => {
    expect(formatMoney('142.0000', 'EUR', 'en').replace(/\s/g, ' ')).toBe('EUR 142.00');
    expect(formatMoney('1234.5', 'EUR', 'tr').replace(/\s/g, ' ')).toBe('EUR 1.234,50');
    expect(formatPercent(75, 'en')).toBe('75.0%');
  });
});
