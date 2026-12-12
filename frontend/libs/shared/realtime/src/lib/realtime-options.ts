import { InjectionToken } from '@angular/core';

export interface RealtimeOptions {
  /** Hub route, same origin (reverse proxy), e.g. `/hubs/ops`. */
  readonly hubUrl: string;
  /** The current access token, refreshed when about to expire; sent as `access_token` (realtime.md §2). */
  readonly accessTokenFactory: () => Promise<string | null> | string | null;
}

export const REALTIME_OPTIONS = new InjectionToken<RealtimeOptions>('REALTIME_OPTIONS');

/** Delays between full restarts once SignalR gave up (or the first start failed); the last one repeats (ms). */
export const RESTART_DELAYS_MS = [2_000, 5_000, 15_000, 30_000];
