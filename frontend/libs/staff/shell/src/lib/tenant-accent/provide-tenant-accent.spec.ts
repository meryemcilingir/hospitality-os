import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AuthStore } from '@hos/shared/auth';
import { ThemeService } from '@hos/shared/design-tokens';
import { vi } from 'vitest';
import { provideTenantAccent } from './provide-tenant-accent';

describe('provideTenantAccent', () => {
  function setup() {
    const currentTenant = signal<{ accent?: { light: string; dark?: string | null } | null } | null>(null);
    const setTenantAccent = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthStore, useValue: { currentTenant } },
        { provide: ThemeService, useValue: { setTenantAccent } },
        provideTenantAccent(),
      ],
    });
    TestBed.inject(ThemeService);
    TestBed.tick();
    return { currentTenant, setTenantAccent };
  }

  it('applies the selected tenant accent and follows tenant changes', () => {
    const { currentTenant, setTenantAccent } = setup();

    currentTenant.set({ accent: { light: '#8A4B2A', dark: '#E0A97E' } });
    TestBed.tick();
    currentTenant.set({ accent: { light: '#24577F', dark: null } });
    TestBed.tick();

    expect(setTenantAccent).toHaveBeenNthCalledWith(2, { light: '#8A4B2A', dark: '#E0A97E' });
    expect(setTenantAccent).toHaveBeenLastCalledWith({ light: '#24577F', dark: undefined });
  });

  it('returns to the neutral default without a session or accent', () => {
    const { currentTenant, setTenantAccent } = setup();

    currentTenant.set({ accent: { light: '#8A4B2A' } });
    TestBed.tick();
    currentTenant.set(null);
    TestBed.tick();

    expect(setTenantAccent).toHaveBeenLastCalledWith(null);
  });
});
