import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AuthStore } from '@hos/shared/auth';
import { RealtimeConnection, RealtimeEnvelope } from '@hos/shared/realtime';
import { NOTIFICATION_CREATED, NotificationsStore } from './notifications.store';

class FakeRealtime {
  private readonly handlers = new Map<string, Set<(envelope: RealtimeEnvelope) => void>>();
  onMessage<T>(type: string, handler: (envelope: RealtimeEnvelope<T>) => void): () => void {
    const set = this.handlers.get(type) ?? new Set();
    set.add(handler as (envelope: RealtimeEnvelope) => void);
    this.handlers.set(type, set);
    return () => set.delete(handler as (envelope: RealtimeEnvelope) => void);
  }
  onReconnected(): () => void {
    return () => undefined;
  }
  deliver(type: string, data: unknown): void {
    this.handlers
      .get(type)
      ?.forEach((handler) => handler({ type, data, sequence: null, occurredAt: '', correlationId: null }));
  }
}

const item = (id: string, readAt: string | null = null) => ({
  id,
  kind: 'conflict',
  severity: 'critical',
  parameters: { room: '108', reason: 'RoomOutOfOrder', count: '1', date: '2026-12-13' },
  link: '/reservations/r-1',
  createdAt: '2026-12-12T11:52:00Z',
  readAt,
});

describe('NotificationsStore', () => {
  let backend: HttpTestingController;
  let realtime: FakeRealtime;
  const settle = () => new Promise<void>((resolve) => setTimeout(resolve));

  beforeEach(() => {
    realtime = new FakeRealtime();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        NotificationsStore,
        { provide: RealtimeConnection, useValue: realtime },
        {
          provide: AuthStore,
          useValue: {
            currentProperty: () => ({ id: 'p-1', name: 'Hotel' }),
            contextKey: () => 't-1:p-1',
            permissionSet: signal(new Set(['notifications.view'])),
          },
        },
      ],
    });
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  it('a_live_hint_loads_the_new_notification_and_marking_it_read_lowers_the_count_at_once', async () => {
    const store = TestBed.inject(NotificationsStore);
    TestBed.tick();
    backend.expectOne('/api/notifications').flush({ unread: 0, items: [] });
    await settle();

    realtime.deliver(NOTIFICATION_CREATED, { id: 'n-1', kind: 'conflict' });
    backend.expectOne('/api/notifications').flush({ unread: 1, items: [item('n-1')] });
    await settle();
    expect(store.unread()).toBe(1);
    expect(store.arrived()).toBe(1);

    const marking = store.markRead('n-1');
    expect(store.unread()).toBe(0); // optimistic
    backend.expectOne((request) => request.url === '/api/notifications/n-1/read').flush(null);
    await settle();
    backend.expectOne('/api/notifications').flush({ unread: 0, items: [item('n-1', '2026-12-12T11:53:00Z')] });
    await marking;
    expect(store.items()[0]?.readAt).not.toBeNull();
  });
});
