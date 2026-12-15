import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { writeDemoSandbox } from '@hos/shared/auth';
import { DemoStore } from './demo.store';

describe('DemoStore', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  });

  function storeWith(minutes: number): DemoStore {
    writeDemoSandbox(localStorage, {
      id: 's-1',
      token: 'secret',
      expiresAt: new Date(Date.now() + minutes * 60_000).toISOString(),
      hotel: { tenantId: 't-1', name: 'Aurora Hotels', accentLight: null, accentDark: null },
      sibling: { tenantId: 't-2', name: 'Harbor City Hotel', accentLight: null, accentDark: null },
    });
    return TestBed.inject(DemoStore);
  }

  it('counts the minutes until the hotel resets', () => {
    const store = storeWith(171);
    expect(store.minutesLeft()).toBe(171);
    expect(store.expired()).toBe(false);
  });

  it('forgets a sandbox the server no longer knows', async () => {
    const store = storeWith(60);
    const http = TestBed.inject(HttpTestingController);

    const verified = store.verify();
    const request = http.expectOne('/api/demo/sandboxes/s-1');
    expect(request.request.headers.get('X-Demo-Token')).toBe('secret');
    request.flush({ code: 'demo.sandbox_not_found' }, { status: 404, statusText: 'Not Found' });

    expect(await verified).toBe(false);
    expect(store.sandbox()).toBeNull();
    expect(localStorage.getItem('hos.demo.sandbox')).toBeNull();
  });
});
