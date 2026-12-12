import { InjectionToken } from '@angular/core';
import { HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { RealtimeOptions } from './realtime-options';

// Kept apart from REALTIME_OPTIONS: apps provide the options in their root config, and the SignalR client must stay
// out of the initial bundle — it loads with the first lazy route that injects RealtimeConnection.

/** Delays of SignalR's own automatic reconnect after a dropped connection (ms). */
export const AUTOMATIC_RECONNECT_DELAYS_MS = [0, 2_000, 5_000, 10_000, 30_000];

/** Builds the hub connection; replaced in tests. */
export const HUB_CONNECTION_FACTORY = new InjectionToken<(options: RealtimeOptions) => HubConnection>(
  'HUB_CONNECTION_FACTORY',
  {
    providedIn: 'root',
    factory: () => (options: RealtimeOptions) =>
      new HubConnectionBuilder()
        .withUrl(options.hubUrl, { accessTokenFactory: async () => (await options.accessTokenFactory()) ?? '' })
        .withAutomaticReconnect(AUTOMATIC_RECONNECT_DELAYS_MS)
        .configureLogging(LogLevel.Warning)
        .build(),
  },
);
