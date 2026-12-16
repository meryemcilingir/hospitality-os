import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AuthStore } from '@hos/shared/auth';
import { RealtimeConnection, RealtimeEnvelope } from '@hos/shared/realtime';
import { room } from './board.fixture';
import { BusinessDayStore } from './business-day.store';
import { ROOM_BOARD_CHANGED, RoomBoardStore } from './room-board.store';
import { TIMELINE_ENTRY_ADDED, TimelineStore } from './timeline.store';

/** A realtime connection the test drives: deliver messages, trigger a reconnect. */
class FakeRealtime {
  private readonly handlers = new Map<string, Set<(envelope: RealtimeEnvelope) => void>>();
  private readonly reconnected = new Set<() => void>();

  onMessage<T>(type: string, handler: (envelope: RealtimeEnvelope<T>) => void): () => void {
    const set = this.handlers.get(type) ?? new Set();
    set.add(handler as (envelope: RealtimeEnvelope) => void);
    this.handlers.set(type, set);
    return () => set.delete(handler as (envelope: RealtimeEnvelope) => void);
  }

  onReconnected(callback: () => void): () => void {
    this.reconnected.add(callback);
    return () => this.reconnected.delete(callback);
  }

  deliver(type: string, data: unknown, sequence: number | null = null): void {
    const envelope: RealtimeEnvelope = { type, data, sequence, occurredAt: '', correlationId: null };
    this.handlers.get(type)?.forEach((handler) => handler(envelope));
  }

  reconnect(): void {
    this.reconnected.forEach((callback) => callback());
  }
}

describe('operations stores', () => {
  let backend: HttpTestingController;
  let realtime: FakeRealtime;
  const permissions = signal(new Set(['hk.board.view', 'timeline.view']));
  const settle = () => new Promise<void>((resolve) => setTimeout(resolve));

  beforeEach(() => {
    realtime = new FakeRealtime();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        RoomBoardStore,
        TimelineStore,
        { provide: BusinessDayStore, useValue: { timeZoneId: signal('Europe/Istanbul') } },
        { provide: RealtimeConnection, useValue: realtime },
        {
          provide: AuthStore,
          useValue: {
            currentProperty: () => ({ id: 'p-1', name: 'Hotel' }),
            contextKey: () => 't-1:p-1',
            permissionSet: permissions,
          },
        },
      ],
    });
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  it('board_applies_live_changes_and_resyncs_after_a_reconnect', async () => {
    const store = TestBed.inject(RoomBoardStore);
    TestBed.tick();
    backend.expectOne('/api/insights/room-board').flush({
      businessDate: '2026-12-12',
      sequence: 2,
      rooms: [room('101', { sequence: 1 }), room('102', { sequence: 2 })],
    });
    await settle();

    realtime.deliver(ROOM_BOARD_CHANGED, { rooms: [room('101', { sequence: 3, occupancy: 'Occupied' })] }, 3);
    expect(store.kpis().occupied).toBe(1);
    expect(store.pulses()['r-101']).toBe(1);

    // A change missed while disconnected arrives with the resync.
    realtime.reconnect();
    backend.expectOne('/api/insights/room-board').flush({
      businessDate: '2026-12-12',
      sequence: 4,
      rooms: [room('101', { sequence: 3, occupancy: 'Occupied' }), room('102', { sequence: 4, cleanliness: 'Dirty' })],
    });
    await settle();

    expect(store.housekeeping().Dirty).toBe(1);
    expect(store.pulses()['r-102']).toBe(1);
    expect(store.sequence()).toBe(4);
  });

  it('timeline_catches_up_after_a_gap_and_after_a_reconnect', async () => {
    const store = TestBed.inject(TimelineStore);
    const entry = (sequence: number) => ({ sequence, eventId: `e-${sequence}`, type: 'x', module: 'frontdesk' });
    TestBed.tick();
    backend
      .expectOne((request) => request.url === '/api/insights/timeline' && !request.params.has('afterSequence'))
      .flush({ entries: [entry(1), entry(2)], latestSequence: 2, resetRequired: false });
    await settle();

    // 3 is missed, 4 arrives: the store asks for everything after 2.
    realtime.deliver(TIMELINE_ENTRY_ADDED, entry(4), 4);
    const catchUp = backend.expectOne((request) => request.params.get('afterSequence') === '2');
    catchUp.flush({ entries: [entry(3), entry(4)], latestSequence: 4, resetRequired: false });
    await settle();
    expect(store.entries().map((item) => item.sequence)).toEqual([4, 3, 2, 1]);

    realtime.reconnect();
    backend
      .expectOne((request) => request.params.get('afterSequence') === '4')
      .flush({ entries: [entry(9)], latestSequence: 9, resetRequired: true });
    await settle();
    expect(store.entries().map((item) => item.sequence)).toEqual([9]);
    expect(store.latestSequence()).toBe(9);
  });

  it('nothing_loads_without_the_permission', () => {
    permissions.set(new Set());
    TestBed.inject(RoomBoardStore);
    TestBed.inject(TimelineStore);
    TestBed.tick();

    backend.expectNone('/api/insights/room-board');
    backend.expectNone((request) => request.url === '/api/insights/timeline');
    permissions.set(new Set(['hk.board.view', 'timeline.view']));
  });
});

describe('BusinessDayStore', () => {
  let backend: HttpTestingController;
  const settle = () => new Promise<void>((resolve) => setTimeout(resolve));

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        BusinessDayStore,
        { provide: RealtimeConnection, useValue: new FakeRealtime() },
        {
          provide: AuthStore,
          useValue: {
            currentProperty: () => ({ id: 'p-1', name: 'Hotel' }),
            contextKey: () => 't-1:p-1',
            permissionSet: signal(new Set(['reservations.view'])),
          },
        },
      ],
    });
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  it('business_day_that_cannot_be_loaded_is_failed_until_a_retry_succeeds', async () => {
    const store = TestBed.inject(BusinessDayStore);
    TestBed.tick();
    backend.expectOne('/api/business-day').flush(null, { status: 503, statusText: 'Service Unavailable' });
    await settle();
    expect(store.failed()).toBe(true);
    expect(store.date()).toBeNull();

    void store.load();
    backend.expectOne('/api/business-day').flush({ date: '2026-12-16', status: 'Open', timeZoneId: 'Europe/Istanbul' });
    await settle();
    expect(store.failed()).toBe(false);
    expect(store.date()).toBe('2026-12-16');

    // A later failure keeps the known date: the pages stay usable.
    void store.load();
    backend.expectOne('/api/business-day').flush(null, { status: 503, statusText: 'Service Unavailable' });
    await settle();
    expect(store.failed()).toBe(false);
    expect(store.date()).toBe('2026-12-16');
  });
});
