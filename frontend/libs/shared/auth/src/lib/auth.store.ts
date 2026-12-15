import { DOCUMENT } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { computed, inject } from '@angular/core';
import {
  Api,
  getMyPermissions,
  login as loginOperation,
  logout as logoutOperation,
  refreshSession,
  selectProperty as selectPropertyOperation,
  SessionResponse,
} from '@hos/shared/api-client';
import { patchState, signalStore, withComputed, withHooks, withMethods, withState } from '@ngrx/signals';
import { firstValueFrom } from 'rxjs';
import { DemoPanel, readDemoSandbox, resolveDemoPanel } from './demo-sandbox';

/** `unknown` until the startup refresh attempt has answered; then `anonymous` or `authenticated`. */
export type AuthStatus = 'unknown' | 'anonymous' | 'authenticated';

interface AuthState {
  readonly status: AuthStatus;
  /** The last session response. The access token lives only here, in memory — never in Web Storage or a cookie. */
  readonly session: SessionResponse | null;
  readonly permissions: readonly string[];
}

/** Refresh this long before the access token expires (15 min lifetime, ADR-0013). */
export const REFRESH_MARGIN_MS = 60_000;
/** A token closer to its expiry than this is refreshed before it is handed to a long-lived connection. */
const FRESHNESS_MS = 30_000;
const MIN_REFRESH_DELAY_MS = 5_000;

const initialState: AuthState = { status: 'unknown', session: null, permissions: [] };

/**
 * Staff session state (frontend-architecture.md §3, §5). The refresh token stays in the httpOnly cookie the browser
 * sends to `/api/sessions/current/*`; the access token is kept in memory and refreshed ahead of expiry, on a 401
 * (via the interceptor) and once at startup to restore a session after a reload. Concurrent refreshes share one
 * request: the API treats a second use of a refresh token as theft and revokes the session.
 *
 * Inside the demo shell (an iframe named as a demo panel, task 2.10) the session comes from the demo role switch
 * instead: a real access token for the panel's role, renewed by switching again with the sandbox's demo token. Panels
 * never use the refresh cookie, which all windows of the origin share.
 */
export const AuthStore = signalStore(
  { providedIn: 'root' },
  withState(initialState),
  withComputed(({ session, permissions }) => ({
    accessToken: computed(() => session()?.accessToken ?? null),
    isAuthenticated: computed(() => session() !== null),
    user: computed(() => session()?.user ?? null),
    tenants: computed(() => session()?.tenants ?? []),
    hasTenant: computed(() => !!session()?.tenantId),
    /**
     * The token's context is usable: a tenant is selected and either a property, or the user holds an
     * organisation-level role there (which works without a property). Otherwise the property picker comes first.
     */
    contextSelected: computed(() => {
      const current = session();
      if (!current?.tenantId) {
        return false;
      }
      return (
        !!current.propertyId ||
        current.roleAssignments.some(
          (assignment) => assignment.tenantId === current.tenantId && assignment.scopeType === 'Organization',
        )
      );
    }),
    currentTenant: computed(() => {
      const current = session();
      return current?.tenants.find((tenant) => tenant.id === current.tenantId) ?? null;
    }),
    currentProperty: computed(() => {
      const current = session();
      const tenant = current?.tenants.find((candidate) => candidate.id === current.tenantId);
      return tenant?.properties.find((property) => property.id === current?.propertyId) ?? null;
    }),
    /** Changes whenever the token's tenant/property changes — realtime groups and stores follow it. */
    contextKey: computed(() => {
      const current = session();
      return current ? `${current.user.id}:${current.tenantId ?? '-'}:${current.propertyId ?? '-'}` : null;
    }),
    permissionSet: computed(() => new Set(permissions())),
  })),
  withMethods((store) => {
    const api = inject(Api);
    const http = inject(HttpClient);
    const window = inject(DOCUMENT).defaultView;
    const demoPanel: DemoPanel | null = resolveDemoPanel(window);
    let refreshing: Promise<boolean> | null = null;
    let refreshTimer: ReturnType<typeof setTimeout> | undefined;

    const cancelTimer = (): void => {
      if (refreshTimer !== undefined) {
        clearTimeout(refreshTimer);
        refreshTimer = undefined;
      }
    };

    const clear = (): void => {
      cancelTimer();
      patchState(store, { status: 'anonymous', session: null, permissions: [] });
    };

    const loadPermissions = async (): Promise<void> => {
      try {
        const response = await api.invoke(getMyPermissions);
        patchState(store, { permissions: response.permissions });
      } catch {
        // The UI hides what it cannot confirm; the API still enforces every permission.
        patchState(store, { permissions: [] });
      }
    };

    /** A demo panel's session: the role switch with the sandbox's token (no sandbox → no session). */
    const switchDemoRole = async (panel: DemoPanel): Promise<SessionResponse> => {
      const sandbox = readDemoSandbox(window?.localStorage);
      if (!sandbox) {
        throw new HttpErrorResponse({ status: 401 });
      }
      return firstValueFrom(
        http.post<SessionResponse>(
          `/api/demo/sandboxes/${sandbox.id}/switch-role`,
          { role: panel.role, hotel: panel.hotel },
          { headers: { 'X-Demo-Token': sandbox.token } },
        ),
      );
    };

    const refresh = (): Promise<boolean> => {
      refreshing ??= (async () => {
        try {
          await apply(demoPanel ? await switchDemoRole(demoPanel) : await api.invoke(refreshSession));
          return true;
        } catch (error) {
          // 401: the session is gone (expired, revoked, reused); 404: the demo sandbox is gone. Anything else (network)
          // keeps the current token.
          if (
            !(error instanceof HttpErrorResponse) ||
            error.status === 401 ||
            error.status === 404 ||
            store.status() === 'unknown'
          ) {
            clear();
          }
          return false;
        } finally {
          refreshing = null;
        }
      })();
      return refreshing;
    };

    const schedule = (session: SessionResponse): void => {
      cancelTimer();
      const delay = Date.parse(session.accessTokenExpiresAt) - Date.now() - REFRESH_MARGIN_MS;
      refreshTimer = setTimeout(() => void refresh(), Math.max(delay, MIN_REFRESH_DELAY_MS));
    };

    const apply = async (session: SessionResponse): Promise<void> => {
      patchState(store, { status: 'authenticated', session, permissions: [] });
      schedule(session);
      await loadPermissions();
    };

    return {
      /** The demo panel this window is (inside the demo shell), or `null`. */
      demoPanel: (): DemoPanel | null => demoPanel,

      /** Startup: a refresh with the cookie restores the session after a reload; no cookie → anonymous. */
      async restore(): Promise<void> {
        if (store.status() === 'unknown') {
          await refresh();
        }
      },

      /** Signs in; rejects with the HTTP error (ProblemDetails `code`) for the page to show. */
      async login(email: string, password: string): Promise<void> {
        await apply(await api.invoke(loginOperation, { body: { email, password } }));
      },

      refresh,

      /** Switches the session to a tenant (organisation level) or one of its properties. */
      async selectProperty(tenantId: string, propertyId: string | null): Promise<void> {
        await apply(await api.invoke(selectPropertyOperation, { body: { tenantId, propertyId } }));
      },

      /** Ends the session on the server (cookie cleared there) and forgets it here, even when the call fails. */
      async logout(): Promise<void> {
        if (demoPanel) {
          clear();
          return;
        }
        try {
          await api.invoke(logoutOperation);
        } catch {
          // Logged out locally regardless; the server session expires with its refresh token.
        } finally {
          clear();
        }
      },

      /** The access token, refreshed first when it is about to expire (for connections that outlive a request). */
      async freshAccessToken(): Promise<string | null> {
        const session = store.session();
        if (session && Date.parse(session.accessTokenExpiresAt) - Date.now() < FRESHNESS_MS) {
          await refresh();
        }
        return store.accessToken();
      },

      /** Forgets the session locally (e.g. after a refresh failed in the interceptor). */
      clear,

      _cancelTimer: cancelTimer,
    };
  }),
  withHooks({
    onDestroy(store) {
      store._cancelTimer();
    },
  }),
);

export type AuthStore = InstanceType<typeof AuthStore>;
