import { HttpContext, HttpContextToken, HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { AuthStore } from './auth.store';

/** Marks a request that was already retried after a refresh, so a second 401 is final. */
const RETRIED_AFTER_REFRESH = new HttpContextToken<boolean>(() => false);

/** Session endpoints authenticate with the refresh cookie (demo endpoints with the demo token) and never trigger a refresh. */
const NO_REFRESH_PATHS = ['/api/sessions', '/api/sessions/current', '/api/sessions/current/refresh'];

function pathOf(url: string): string | null {
  const parsed = new URL(url, globalThis.location?.origin ?? 'http://localhost');
  const sameOrigin = !/^[a-z][a-z\d+\-.]*:/i.test(url) || parsed.origin === globalThis.location?.origin;
  return sameOrigin ? parsed.pathname : null;
}

/** Our own API and hubs only: a token is never sent to another origin. */
export function isApiRequest(url: string): boolean {
  const path = pathOf(url);
  return path !== null && (path.startsWith('/api/') || path === '/api' || path.startsWith('/hubs/'));
}

function withToken(request: HttpRequest<unknown>, token: string | null): HttpRequest<unknown> {
  return token ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request;
}

/**
 * Adds the in-memory access token to API calls. On a 401 it refreshes once (shared by concurrent requests) and retries
 * the request with the new token; when the refresh fails the session is cleared and the original 401 is passed on.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  if (!isApiRequest(request.url)) {
    return next(request);
  }

  const auth = inject(AuthStore);
  const path = pathOf(request.url);
  const outgoing = withToken(request, auth.accessToken());
  if (path !== null && (NO_REFRESH_PATHS.includes(path) || path.startsWith('/api/demo/'))) {
    return next(outgoing);
  }

  return next(outgoing).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401 || request.context.get(RETRIED_AFTER_REFRESH)) {
        return throwError(() => error);
      }

      return from(auth.refresh()).pipe(
        switchMap((refreshed) =>
          refreshed
            ? next(
                withToken(
                  request.clone({ context: request.context.set(RETRIED_AFTER_REFRESH, true) }),
                  auth.accessToken(),
                ),
              )
            : throwError(() => error),
        ),
      );
    }),
  );
};

/** `X-Correlation-Id` per API call, so a UI action can be found in the backend logs and traces. */
export const correlationIdInterceptor: HttpInterceptorFn = (request, next) =>
  isApiRequest(request.url) && !request.headers.has('X-Correlation-Id')
    ? next(request.clone({ setHeaders: { 'X-Correlation-Id': crypto.randomUUID().replaceAll('-', '') } }))
    : next(request);

/**
 * The `Idempotency-Key` of a command that creates money, inventory or stays (rule E5). The caller keeps one key per user
 * action — a retry of the same action sends the same key, so the server answers it once.
 */
export const IDEMPOTENCY_KEY = new HttpContextToken<string | null>(() => null);

/** A context for `Api.invoke` that sends `key` as `Idempotency-Key`. */
export function idempotent(key: string): HttpContext {
  return new HttpContext().set(IDEMPOTENCY_KEY, key);
}

/** Sends the request's `IDEMPOTENCY_KEY` context value as the `Idempotency-Key` header (our API only). */
export const idempotencyKeyInterceptor: HttpInterceptorFn = (request, next) => {
  const key = request.context.get(IDEMPOTENCY_KEY);
  return key && isApiRequest(request.url)
    ? next(request.clone({ setHeaders: { 'Idempotency-Key': key } }))
    : next(request);
};
