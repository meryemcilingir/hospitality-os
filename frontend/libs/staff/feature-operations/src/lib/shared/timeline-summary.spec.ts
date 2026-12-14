import { TimelineEntryResponse } from '@hos/shared/api-client';
import { entryIcon, isCritical, summaryKey, summaryParams } from './timeline-summary';

function entry(type: string, summaryArgs: Record<string, string>): TimelineEntryResponse {
  return {
    type,
    module: type.split('.')[0] ?? '',
    summaryKey: `timeline.${type}`,
    summaryArgs,
    sequence: 1,
    eventId: 'e',
    occurredAt: '2026-12-12T11:52:00Z',
    actorId: null,
    actorType: 'User',
    correlationId: null,
    payload: {} as TimelineEntryResponse['payload'],
    roomId: null,
    roomNumber: summaryArgs['room'] ?? null,
  };
}

describe('timeline summaries', () => {
  const translations: Record<string, string> = {
    'board.cleanliness.Dirty': 'Dirty',
    'board.operational.OutOfOrder': 'Out of order',
    'opsTimeline.values.paymentMethod.Card': 'card',
  };
  const translate = (key: string) => translations[key] ?? key;

  it('dates_money_and_enum_values_become_readable_text', () => {
    expect(
      summaryParams(entry('frontdesk.stay-extended', { room: '204', departure: '2026-12-16' }), 'en', translate),
    ).toEqual({
      room: '204',
      departure: '16 Dec',
    });
    const payment = summaryParams(
      entry('billing.payment-recorded', { amount: '142.00', currency: 'EUR', method: 'Card' }),
      'en',
      translate,
    );
    expect(payment['amount']?.replace(/\s/g, ' ')).toBe('EUR 142.00');
    expect(payment['method']).toBe('card');
    expect(
      summaryParams(entry('housekeeping.room-cleanliness-changed', { room: '204', state: 'Dirty' }), 'en', translate)[
        'state'
      ],
    ).toBe('dirty');
  });

  it('an_unknown_enum_value_falls_back_to_the_raw_value', () => {
    expect(summaryParams(entry('billing.payment-recorded', { method: 'Voucher' }), 'en', translate)['method']).toBe(
      'Voucher',
    );
  });

  it('sentence_variants_icons_and_critical_entries', () => {
    expect(summaryKey(entry('frontdesk.stay-checked-out', { early: 'true' }))).toBe(
      'timeline.frontdesk.stay-checked-out-early',
    );
    expect(summaryKey(entry('frontdesk.stay-checked-in', { walkIn: 'false' }))).toBe(
      'timeline.frontdesk.stay-checked-in',
    );
    expect(summaryKey(entry('maintenance.room-operational-status-changed', { to: '2026-12-14' }))).toBe(
      'timeline.maintenance.room-operational-status-changed-until',
    );
    expect(entryIcon(entry('housekeeping.room-cleanliness-changed', { state: 'Inspected' }))).toBe('verified');
    expect(isCritical(entry('maintenance.room-operational-status-changed', { state: 'OutOfOrder' }))).toBe(true);
    expect(isCritical(entry('frontdesk.stay-checked-in', {}))).toBe(false);
  });
});
