import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { ConnectionStatusComponent } from './connection-status.component';

describe('ConnectionStatusComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [
        TranslocoTestingModule.forRoot({
          langs: { en: { ui: { connection: { connected: 'Live', reconnecting: 'Reconnecting…' } } } },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        }),
      ],
    });
  });

  it('status_is_announced_as_text_not_only_as_colour', async () => {
    const fixture = TestBed.createComponent(ConnectionStatusComponent);
    fixture.componentRef.setInput('status', 'connected');
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;

    expect(host.getAttribute('role')).toBe('status');
    expect(host.textContent).toContain('Live');

    fixture.componentRef.setInput('status', 'reconnecting');
    await fixture.whenStable();
    expect(host.textContent).toContain('Reconnecting…');
    expect(host.dataset['status']).toBe('reconnecting');
  });
});
