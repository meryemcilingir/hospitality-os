import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { AuthStore } from './auth.store';
import { authInterceptor, correlationIdInterceptor, isApiRequest } from './http-interceptors';
import { sessionResponse } from './session.fixture';

describe('AuthStore and authInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;
  let auth: AuthStore;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([correlationIdInterceptor, authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthStore);
  });

  afterEach(() => {
    auth.clear();
    backend.verify();
  });

  /** Lets awaited promises inside the store continue before the next request is expected. */
  const settle = () => new Promise<void>((resolve) => setTimeout(resolve));

  async function signIn(): Promise<void> {
    const login = auth.login('reception@aurora.test', 'secret');
    backend.expectOne('/api/sessions').flush(sessionResponse());
    await settle();
    backend
      .expectOne('/api/me/permissions')
      .flush({ tenantId: 't-1', propertyId: 'p-1', permissions: ['hk.board.view'] });
    await login;
  }

  it('login_success_keeps_the_token_in_memory_only_and_loads_permissions', async () => {
    await signIn();

    expect(auth.isAuthenticated()).toBe(true);
    expect(auth.accessToken()).toBe('access-1');
    expect(auth.currentProperty()?.name).toBe('Aurora Istanbul');
    expect(auth.permissionSet().has('hk.board.view')).toBe(true);
    expect(JSON.stringify({ ...localStorage })).not.toContain('access-1');
    expect(JSON.stringify({ ...sessionStorage })).not.toContain('access-1');
  });

  it('interceptor_adds_bearer_and_correlation_id_to_api_calls_only', async () => {
    await signIn();

    void firstValueFrom(http.get('/api/rooms'));
    void firstValueFrom(http.get('https://example.org/api/rooms'));
    void firstValueFrom(http.get('/i18n/en.json'));

    const api = backend.expectOne('/api/rooms');
    expect(api.request.headers.get('Authorization')).toBe('Bearer access-1');
    expect(api.request.headers.get('X-Correlation-Id')).toMatch(/^[0-9a-f]{32}$/);
    const foreign = backend.expectOne('https://example.org/api/rooms');
    expect(foreign.request.headers.has('Authorization')).toBe(false);
    const asset = backend.expectOne('/i18n/en.json');
    expect(asset.request.headers.has('Authorization')).toBe(false);
    [api, foreign, asset].forEach((request) => request.flush({}));
  });

  it('expired_token_401_refreshes_once_for_concurrent_requests_and_retries_with_the_new_token', async () => {
    await signIn();

    const first = firstValueFrom(http.get('/api/a'));
    const second = firstValueFrom(http.get('/api/b'));
    backend.expectOne('/api/a').flush(null, { status: 401, statusText: 'Unauthorized' });
    backend.expectOne('/api/b').flush(null, { status: 401, statusText: 'Unauthorized' });

    backend.expectOne('/api/sessions/current/refresh').flush(sessionResponse({ accessToken: 'access-2' }));
    await settle();
    backend.expectOne('/api/me/permissions').flush({ tenantId: 't-1', propertyId: 'p-1', permissions: [] });
    await settle();

    const retriedA = backend.expectOne('/api/a');
    const retriedB = backend.expectOne('/api/b');
    expect(retriedA.request.headers.get('Authorization')).toBe('Bearer access-2');
    expect(retriedB.request.headers.get('Authorization')).toBe('Bearer access-2');
    retriedA.flush({ ok: 'a' });
    retriedB.flush({ ok: 'b' });
    await expect(first).resolves.toEqual({ ok: 'a' });
    await expect(second).resolves.toEqual({ ok: 'b' });
  });

  it('failed_refresh_clears_the_session_and_passes_the_401_on', async () => {
    await signIn();

    const call = firstValueFrom(http.get('/api/a'));
    backend.expectOne('/api/a').flush(null, { status: 401, statusText: 'Unauthorized' });
    backend
      .expectOne('/api/sessions/current/refresh')
      .flush({ code: 'auth.refresh_token_reused' }, { status: 401, statusText: 'Unauthorized' });

    await expect(call).rejects.toMatchObject({ status: 401 });
    expect(auth.isAuthenticated()).toBe(false);
    expect(auth.status()).toBe('anonymous');
  });

  it('a_second_401_after_the_retry_is_final', async () => {
    await signIn();

    const call = firstValueFrom(http.get('/api/a'));
    backend.expectOne('/api/a').flush(null, { status: 401, statusText: 'Unauthorized' });
    backend.expectOne('/api/sessions/current/refresh').flush(sessionResponse({ accessToken: 'access-2' }));
    await settle();
    backend.expectOne('/api/me/permissions').flush({ tenantId: 't-1', propertyId: 'p-1', permissions: [] });
    await settle();
    backend.expectOne('/api/a').flush(null, { status: 401, statusText: 'Unauthorized' });

    await expect(call).rejects.toMatchObject({ status: 401 });
    backend.expectNone('/api/sessions/current/refresh');
  });

  it('restore_without_a_cookie_ends_anonymous', async () => {
    const restore = auth.restore();
    backend
      .expectOne('/api/sessions/current/refresh')
      .flush({ code: 'auth.invalid_refresh_token' }, { status: 401, statusText: 'Unauthorized' });
    await restore;

    expect(auth.status()).toBe('anonymous');
  });

  it('logout_clears_the_session_even_when_the_call_fails', async () => {
    await signIn();

    const logout = auth.logout();
    const request = backend.expectOne('/api/sessions/current');
    expect(request.request.method).toBe('DELETE');
    request.flush(null, { status: 500, statusText: 'Server Error' });
    await logout;

    expect(auth.isAuthenticated()).toBe(false);
    expect(auth.permissionSet().size).toBe(0);
  });

  it('selectProperty_switches_context_and_reloads_permissions', async () => {
    await signIn();
    const before = auth.contextKey();

    const select = auth.selectProperty('t-1', 'p-2');
    const request = backend.expectOne('/api/sessions/current/select-property');
    expect(request.request.body).toEqual({ tenantId: 't-1', propertyId: 'p-2' });
    request.flush(
      sessionResponse({
        accessToken: 'access-3',
        propertyId: 'p-2',
        tenants: [
          {
            id: 't-1',
            name: 'Aurora Hotels',
            properties: [
              { id: 'p-1', name: 'Aurora Istanbul' },
              { id: 'p-2', name: 'Aurora Bodrum' },
            ],
            accent: null,
          },
        ],
      }),
    );
    await settle();
    backend.expectOne('/api/me/permissions').flush({ tenantId: 't-1', propertyId: 'p-2', permissions: ['folio.view'] });
    await select;

    expect(auth.currentProperty()?.name).toBe('Aurora Bodrum');
    expect(auth.contextKey()).not.toBe(before);
    expect([...auth.permissionSet()]).toEqual(['folio.view']);
  });

  it('isApiRequest_matches_relative_and_same_origin_api_and_hub_urls_only', () => {
    expect(isApiRequest('/api/rooms')).toBe(true);
    expect(isApiRequest('/hubs/ops/negotiate')).toBe(true);
    expect(isApiRequest(`${location.origin}/api/rooms`)).toBe(true);
    expect(isApiRequest('https://evil.example/api/rooms')).toBe(false);
    expect(isApiRequest('/apiary')).toBe(false);
    expect(isApiRequest('/i18n/tr.json')).toBe(false);
  });
});
