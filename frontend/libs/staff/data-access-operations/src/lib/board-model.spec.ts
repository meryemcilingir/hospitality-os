import {
  attentionItems,
  boardKpis,
  EMPTY_FILTER,
  floorsOf,
  housekeepingCounts,
  isOverdue,
  matchesFilter,
  mergeRooms,
} from './board-model';
import { sumMoney } from './money';
import { folioSummary } from './room-details';
import { mergeTimeline } from './timeline-model';
import { room } from './board.fixture';

describe('board model', () => {
  it('occupancy_is_occupied_over_sellable_and_out_of_service_stays_sellable', () => {
    const rooms = [
      room('101', { occupancy: 'Occupied', departureToday: true }),
      room('102', { occupancy: 'Occupied' }),
      room('103', { operational: 'OutOfOrder' }),
      room('104', { operational: 'OutOfService' }),
      room('105', { arrivalToday: true }),
    ];

    expect(boardKpis(rooms)).toEqual({
      total: 5,
      sellable: 4,
      occupied: 2,
      occupancyPercent: 50,
      arrivals: 1,
      departures: 1,
      outOfOrder: 1,
      outOfService: 1,
    });
    expect(boardKpis([]).occupancyPercent).toBeNull();
  });

  it('housekeeping_counts_every_room_including_unreported_ones', () => {
    const counts = housekeepingCounts([
      room('101', { cleanliness: 'Dirty' }),
      room('102', { cleanliness: 'Inspected' }),
      room('103', { cleanliness: null }),
    ]);

    expect(counts).toEqual({ Dirty: 1, Cleaning: 0, Clean: 0, Inspected: 1, notReported: 1, total: 3 });
  });

  it('attention_lists_conflicts_first_then_dirty_arrivals_dnd_and_out_of_order', () => {
    const items = attentionItems([
      room('312', { operational: 'OutOfOrder' }),
      room('204', { privacy: 'DoNotDisturb', cleanliness: 'Dirty' }),
      room('208', { arrivalToday: true, cleanliness: 'Dirty' }),
      room('108', { operational: 'OutOfOrder', flags: ['Conflict'] }),
      room('209', { arrivalToday: true, cleanliness: 'Clean' }),
    ]);

    expect(items.map((item) => `${item.number}:${item.kind}`)).toEqual([
      '108:conflict',
      '208:arrivalDirty',
      '204:dndDirty',
      '312:outOfOrder',
    ]);
    expect(items[0]?.severity).toBe('critical');
  });

  it('dirty_arrivals_show_their_eta_overdue_first_then_soonest', () => {
    const rooms = [
      room('210', { arrivalToday: true, cleanliness: 'Dirty' }),
      room('208', { arrivalToday: true, cleanliness: 'Dirty', expectedArrivalTime: '15:20:00' }),
      room('110', { arrivalToday: true, cleanliness: 'Dirty', expectedArrivalTime: '13:00:00' }),
      room('102', { arrivalToday: true, cleanliness: 'Dirty', expectedArrivalTime: '18:00:00' }),
    ];

    const items = attentionItems(rooms, '2026-12-12', { date: '2026-12-12', time: '14:52' });

    expect(items.map((item) => `${item.number}:${item.eta}:${item.overdue}`)).toEqual([
      '110:13:00:true',
      '208:15:20:false',
      '102:18:00:false',
      '210:null:false',
    ]);
    expect(items[0]?.severity).toBe('critical');
    expect(items[1]?.severity).toBe('warning');
  });

  it('an_arrival_is_overdue_at_its_eta_or_once_the_calendar_passed_the_business_date', () => {
    expect(isOverdue('15:20', '2026-12-12', { date: '2026-12-12', time: '15:19' })).toBe(false);
    expect(isOverdue('15:20', '2026-12-12', { date: '2026-12-12', time: '15:20' })).toBe(true);
    expect(isOverdue('23:00', '2026-12-12', { date: '2026-12-13', time: '00:30' })).toBe(true);
    expect(isOverdue(null, '2026-12-12', { date: '2026-12-13', time: '00:30' })).toBe(false);
    expect(isOverdue('15:20', '2026-12-12', null)).toBe(false);
  });

  it('filters_combine_every_dimension', () => {
    const dirtyOccupied = room('201', { occupancy: 'Occupied', cleanliness: 'Dirty' });

    expect(matchesFilter(dirtyOccupied, { ...EMPTY_FILTER, floor: 2, cleanliness: 'Dirty' })).toBe(true);
    expect(matchesFilter(dirtyOccupied, { ...EMPTY_FILTER, floor: 2, occupancy: 'Vacant' })).toBe(false);
    expect(matchesFilter(dirtyOccupied, { ...EMPTY_FILTER, roomTypeId: 't-dlx' })).toBe(false);
  });

  it('floors_are_listed_top_down_with_rooms_in_number_order', () => {
    const floors = floorsOf([room('110'), room('302'), room('109'), room('301')]);

    expect(floors.map((floor) => [floor.floor, floor.first, floor.last])).toEqual([
      [3, '301', '302'],
      [1, '109', '110'],
    ]);
  });

  it('a_change_replaces_a_room_only_with_a_higher_sequence', () => {
    const current = { 'r-101': room('101', { sequence: 5, occupancy: 'Occupied' }) };

    const stale = mergeRooms(current, [room('101', { sequence: 4 })]);
    expect(stale.rooms['r-101']?.occupancy).toBe('Occupied');
    expect(stale.changed).toEqual([]);

    const newer = mergeRooms(current, [room('101', { sequence: 6 })]);
    expect(newer.rooms['r-101']?.occupancy).toBe('Vacant');
    expect(newer.changed).toEqual(['r-101']);
  });
});

describe('timeline and money helpers', () => {
  const entry = (sequence: number) =>
    ({ sequence, eventId: `e-${sequence}` }) as unknown as Parameters<typeof mergeTimeline>[0][number];

  it('timeline_merge_deduplicates_by_sequence_newest_first', () => {
    const merged = mergeTimeline([entry(2), entry(1)], [entry(3), entry(2)]);

    expect(merged.map((item) => item.sequence)).toEqual([3, 2, 1]);
    expect(mergeTimeline([], [entry(1), entry(2), entry(3)], 2).map((item) => item.sequence)).toEqual([3, 2]);
  });

  it('money_sums_are_exact_decimal_strings', () => {
    expect(
      sumMoney(
        [
          { amount: '0.1000', currency: 'EUR' },
          { amount: '0.2', currency: 'EUR' },
        ],
        'EUR',
      ).amount,
    ).toBe('0.3000');
    expect(sumMoney([{ amount: '-12.5', currency: 'EUR' }], 'EUR').amount).toBe('-12.5000');
    expect(sumMoney([], 'EUR').amount).toBe('0.0000');
  });

  it('folio_summary_ignores_reversed_entries_and_reversals', () => {
    const money = (amount: string) => ({ amount, currency: 'EUR' });
    const summary = folioSummary({
      id: 'f',
      stayId: 's',
      status: 'Open',
      openedAt: '',
      closedAt: null,
      balance: money('142.0000'),
      entries: [
        { type: 'Charge', amount: money('142.0000'), isReversed: false },
        { type: 'Charge', amount: money('142.0000'), isReversed: false },
        { type: 'Charge', amount: money('30.0000'), isReversed: true },
        { type: 'Reversal', amount: money('-30.0000'), isReversed: false },
        { type: 'Payment', amount: money('142.0000'), isReversed: false },
      ],
    } as unknown as Parameters<typeof folioSummary>[0]);

    expect(summary.charges.amount).toBe('284.0000');
    expect(summary.payments.amount).toBe('142.0000');
    expect(summary.balance.amount).toBe('142.0000');
  });
});
