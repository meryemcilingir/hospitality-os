import { TestBed } from '@angular/core/testing';
import type { HubConnection } from '@microsoft/signalr';
import { RealtimeConnection } from './realtime-connection';
import { HUB_CONNECTION_FACTORY } from './hub-connection-factory';
import { REALTIME_OPTIONS, RESTART_DELAYS_MS } from './realtime-options';

/** Just enough of a HubConnection to drive the lifecycle callbacks by hand. */
class FakeHub {
  startResult: Promise<void> = Promise.resolve();
  readonly handlers = new Map<string, (...args: unknown[]) => void>();
  close?: (error?: Error) => void;
  reconnecting?: () => void;
  reconnected?: () => void;
  stopped = false;

  start = vi.fn(() => this.startResult);
  stop = vi.fn(async () => {
    this.stopped = true;
  });
  on(method: string, handler: (...args: unknown[]) => void) {
    this.handlers.set(method, handler);
  }
  onclose(callback: (error?: Error) => void) {
    this.close = callback;
  }
  onreconnecting(callback: () => void) {
    this.reconnecting = callback;
  }
  onreconnected(callback: () => void) {
    this.reconnected = callback;
  }
}

describe('RealtimeConnection', () => {
  let hubs: FakeHub[];
  let nextStart: () => Promise<void>;

  beforeEach(() => {
    vi.useFakeTimers();
    hubs = [];
    nextStart = () => Promise.resolve();
    TestBed.configureTestingModule({
      providers: [
        { provide: REALTIME_OPTIONS, useValue: { hubUrl: '/hubs/ops', accessTokenFactory: () => 'token' } },
        {
          provide: HUB_CONNECTION_FACTORY,
          useValue: () => {
            const hub = new FakeHub();
            hub.startResult = nextStart();
            hubs.push(hub);
            return Promise.resolve(hub as unknown as HubConnection);
          },
        },
      ],
    });
  });

  afterEach(() => vi.useRealTimers());

  it('start_connects_and_dispatches_server_messages_to_subscribers', async () => {
    const realtime = TestBed.inject(RealtimeConnection);
    const received: unknown[] = [];
    realtime.on<[string]>('RoomChanged', (room) => received.push(room));

    await realtime.start();
    hubs[0]?.handlers.get('RoomChanged')?.('214');

    expect(realtime.status()).toBe('connected');
    expect(received).toEqual(['214']);
  });

  it('automatic_reconnect_shows_reconnecting_and_triggers_resync', async () => {
    const realtime = TestBed.inject(RealtimeConnection);
    const resync = vi.fn();
    realtime.onReconnected(resync);
    await realtime.start();

    hubs[0]?.reconnecting?.();
    expect(realtime.status()).toBe('reconnecting');

    hubs[0]?.reconnected?.();
    expect(realtime.status()).toBe('connected');
    expect(resync).toHaveBeenCalledTimes(1);
  });

  it('closed_connection_is_restarted_with_backoff_then_resyncs', async () => {
    const realtime = TestBed.inject(RealtimeConnection);
    const resync = vi.fn();
    realtime.onReconnected(resync);
    await realtime.start();

    nextStart = () => Promise.reject(new Error('server down'));
    hubs[0]?.close?.(new Error('gone'));
    expect(realtime.status()).toBe('reconnecting');

    await vi.advanceTimersByTimeAsync(RESTART_DELAYS_MS[0] ?? 0);
    expect(hubs).toHaveLength(2);
    expect(realtime.status()).toBe('reconnecting');

    nextStart = () => Promise.resolve();
    await vi.advanceTimersByTimeAsync(RESTART_DELAYS_MS[1] ?? 0);
    expect(hubs).toHaveLength(3);
    expect(realtime.status()).toBe('connected');
    expect(resync).toHaveBeenCalledTimes(1);
  });

  it('stop_disconnects_and_does_not_reconnect', async () => {
    const realtime = TestBed.inject(RealtimeConnection);
    await realtime.start();

    await realtime.stop();
    hubs[0]?.close?.();
    await vi.advanceTimersByTimeAsync(60_000);

    expect(hubs[0]?.stopped).toBe(true);
    expect(hubs).toHaveLength(1);
    expect(realtime.status()).toBe('disconnected');
  });

  it('restart_opens_a_new_connection_for_the_new_token_context', async () => {
    const realtime = TestBed.inject(RealtimeConnection);
    const received: unknown[] = [];
    realtime.on('Ping', (value) => received.push(value));
    await realtime.start();

    await realtime.restart();
    hubs[1]?.handlers.get('Ping')?.(1);

    expect(hubs[0]?.stopped).toBe(true);
    expect(hubs).toHaveLength(2);
    expect(realtime.status()).toBe('connected');
    expect(received).toEqual([1]);
  });

  it('stop_while_the_signalr_client_loads_never_connects', async () => {
    let loaded!: () => void;
    const loading = new Promise<void>((resolve) => (loaded = resolve));
    const hub = new FakeHub();
    TestBed.overrideProvider(HUB_CONNECTION_FACTORY, {
      useValue: async () => {
        await loading;
        return hub as unknown as HubConnection;
      },
    });
    const realtime = TestBed.inject(RealtimeConnection);

    const started = realtime.start();
    void realtime.start(); // a second start while loading creates nothing more
    await realtime.stop();
    loaded();
    await started;

    expect(hub.start).not.toHaveBeenCalled();
    expect(realtime.status()).toBe('disconnected');
  });

  it('a_failed_client_load_is_retried_like_a_failed_start', async () => {
    let attempts = 0;
    const hub = new FakeHub();
    hub.startResult = Promise.resolve();
    TestBed.overrideProvider(HUB_CONNECTION_FACTORY, {
      useValue: async () => {
        attempts++;
        if (attempts === 1) {
          throw new Error('chunk failed to load');
        }
        return hub as unknown as HubConnection;
      },
    });
    const realtime = TestBed.inject(RealtimeConnection);

    await realtime.start();
    expect(realtime.status()).toBe('reconnecting');
    await vi.advanceTimersByTimeAsync(RESTART_DELAYS_MS[0] ?? 0);

    expect(attempts).toBe(2);
    expect(realtime.status()).toBe('connected');
  });
});
