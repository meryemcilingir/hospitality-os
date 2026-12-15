import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { ConnectionStatus } from '@hos/shared/util';
import type { HubConnection } from '@microsoft/signalr';
import { HUB_CONNECTION_FACTORY } from './hub-connection-factory';
import { REALTIME_MESSAGE_METHOD, RealtimeEnvelope } from './realtime-message';
import { REALTIME_OPTIONS, RESTART_DELAYS_MS } from './realtime-options';

type Handler = (...args: unknown[]) => void;

/**
 * The one SignalR connection of the app session (frontend-architecture.md §4, realtime.md). Server → client only;
 * groups are decided by the server from the token, so a property switch needs {@link restart}. After every
 * reconnect — SignalR's automatic one or a full restart — the registered `onReconnected` callbacks run, so stores
 * refetch what they may have missed (resync, realtime.md §5).
 */
@Injectable({ providedIn: 'root' })
export class RealtimeConnection {
  private readonly options = inject(REALTIME_OPTIONS);
  private readonly createConnection = inject(HUB_CONNECTION_FACTORY);

  private readonly statusSignal = signal<ConnectionStatus>('disconnected');
  /** Shown by the shell's connection indicator. */
  readonly status = this.statusSignal.asReadonly();

  private readonly handlers = new Map<string, Set<Handler>>();
  private readonly reconnectedCallbacks = new Set<() => void>();
  private connection: HubConnection | null = null;
  /** A connection is being created (the SignalR client may still be loading). */
  private creating = false;
  private wanted = false;
  private restartAttempt = 0;
  private restartTimer: ReturnType<typeof setTimeout> | undefined;
  /** Whether a connection existed before: the next successful start is then a reconnect (resync needed). */
  private wasConnected = false;

  constructor() {
    inject(DestroyRef).onDestroy(() => void this.stop());
  }

  /** Connects (idempotent) and keeps reconnecting until {@link stop}. */
  async start(): Promise<void> {
    this.wanted = true;
    if (this.connection || this.creating) {
      return;
    }

    this.creating = true;
    let connection: HubConnection;
    try {
      connection = await this.createConnection(this.options);
    } catch {
      // The client could not be loaded (offline, new deployment): try again like a failed start.
      if (this.wanted) {
        this.scheduleRestart();
      }
      return;
    } finally {
      this.creating = false;
    }

    // Stopped, or started by someone else, while the client loaded.
    if (!this.wanted || this.connection) {
      return;
    }

    this.connection = connection;
    for (const method of this.handlers.keys()) {
      connection.on(method, (...args: unknown[]) => this.dispatch(method, args));
    }

    connection.onreconnecting(() => this.statusSignal.set('reconnecting'));
    connection.onreconnected(() => {
      this.statusSignal.set('connected');
      this.notifyReconnected();
    });
    connection.onclose(() => {
      if (this.connection !== connection) {
        return;
      }

      this.connection = null;
      if (this.wanted) {
        this.scheduleRestart();
      } else {
        this.statusSignal.set('disconnected');
      }
    });

    await this.connect(connection);
  }

  /** Disconnects and stops reconnecting (logout). */
  async stop(): Promise<void> {
    this.wanted = false;
    this.wasConnected = false;
    this.clearRestartTimer();
    const connection = this.connection;
    this.connection = null;
    this.statusSignal.set('disconnected');
    if (connection) {
      await connection.stop().catch(() => undefined);
    }
  }

  /** New token context (property switch): the server derives groups only when a connection starts. */
  async restart(): Promise<void> {
    const connection = this.connection;
    this.connection = null;
    this.clearRestartTimer();
    if (connection) {
      await connection.stop().catch(() => undefined);
    }
    await this.start();
  }

  /** Subscribes to a server → client message; returns the unsubscribe function. */
  on<T extends unknown[]>(method: string, handler: (...args: T) => void): () => void {
    let set = this.handlers.get(method);
    if (!set) {
      set = new Set();
      this.handlers.set(method, set);
      this.connection?.on(method, (...args: unknown[]) => this.dispatch(method, args));
    }

    set.add(handler as Handler);
    return () => set.delete(handler as Handler);
  }

  /** Subscribes to the server's messages of one type (see {@link RealtimeEnvelope}); returns the unsubscribe function. */
  onMessage<TData>(type: string, handler: (envelope: RealtimeEnvelope<TData>) => void): () => void {
    return this.on<[RealtimeEnvelope<TData>]>(REALTIME_MESSAGE_METHOD, (envelope) => {
      if (envelope?.type === type) {
        handler(envelope);
      }
    });
  }

  /** Runs after every reconnect, e.g. a store's `resync()`; returns the unsubscribe function. */
  onReconnected(callback: () => void): () => void {
    this.reconnectedCallbacks.add(callback);
    return () => this.reconnectedCallbacks.delete(callback);
  }

  private async connect(connection: HubConnection): Promise<void> {
    this.statusSignal.set(this.wasConnected || this.restartAttempt > 0 ? 'reconnecting' : 'connecting');
    try {
      await connection.start();
    } catch {
      if (this.connection === connection) {
        this.connection = null;
        if (this.wanted) {
          this.scheduleRestart();
        }
      }
      return;
    }

    if (this.connection !== connection) {
      return;
    }

    const reconnect = this.wasConnected;
    this.restartAttempt = 0;
    this.wasConnected = true;
    this.statusSignal.set('connected');
    if (reconnect) {
      this.notifyReconnected();
    }
  }

  private scheduleRestart(): void {
    this.statusSignal.set('reconnecting');
    this.clearRestartTimer();
    const delay = RESTART_DELAYS_MS[Math.min(this.restartAttempt, RESTART_DELAYS_MS.length - 1)];
    this.restartAttempt++;
    this.restartTimer = setTimeout(() => {
      this.restartTimer = undefined;
      if (this.wanted && !this.connection) {
        void this.start();
      }
    }, delay);
  }

  private clearRestartTimer(): void {
    if (this.restartTimer !== undefined) {
      clearTimeout(this.restartTimer);
      this.restartTimer = undefined;
    }
  }

  private dispatch(method: string, args: unknown[]): void {
    for (const handler of this.handlers.get(method) ?? []) {
      handler(...args);
    }
  }

  private notifyReconnected(): void {
    for (const callback of this.reconnectedCallbacks) {
      callback();
    }
  }
}
