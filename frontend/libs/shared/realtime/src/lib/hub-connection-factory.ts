import { InjectionToken } from '@angular/core';
import type { HubConnection } from '@microsoft/signalr';
import { RealtimeOptions } from './realtime-options';

// The SignalR client (≈ 65 kB) must stay out of the initial bundle: apps provide REALTIME_OPTIONS in their root config,
// which imports this library, so the client is loaded with a dynamic import when the first connection starts (after
// sign-in). Only types are imported statically.

/** Delays of SignalR's own automatic reconnect after a dropped connection (ms). */
export const AUTOMATIC_RECONNECT_DELAYS_MS = [0, 2_000, 5_000, 10_000, 30_000];

/** Builds the hub connection, loading the SignalR client on first use; replaced in tests. */
export const HUB_CONNECTION_FACTORY = new InjectionToken<(options: RealtimeOptions) => Promise<HubConnection>>(
  'HUB_CONNECTION_FACTORY',
  {
    providedIn: 'root',
    factory: () => async (options: RealtimeOptions) => {
      const { HubConnectionBuilder, LogLevel } = await import('@microsoft/signalr');
      return new HubConnectionBuilder()
        .withUrl(options.hubUrl, { accessTokenFactory: async () => (await options.accessTokenFactory()) ?? '' })
        .withAutomaticReconnect(AUTOMATIC_RECONNECT_DELAYS_MS)
        .configureLogging(LogLevel.Warning)
        .build();
    },
  },
);
