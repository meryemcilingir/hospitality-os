import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { idempotencyKeyInterceptor } from '@hos/shared/auth';
import { I18N_OPTIONS } from '@hos/shared/i18n';
import { MAT_DIALOG_DATA, MatDialogRef } from '@hos/shared/ui';
import { BusinessDayStore } from '@hos/staff/data-access-operations';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { CheckInDialog } from './dialogs/check-in.dialog';
import { trimAmount } from './dialogs/folio.dialogs';
import { NightAuditPage } from './night-audit/night-audit.page';
import { actionErrorKey } from './shared/action-error';

function problem(code: string, status = 422) {
  return { status, statusText: 'Error', body: { code, title: 'x' } };
}

function configure(extra: unknown[] = []) {
  TestBed.configureTestingModule({
    imports: [
      TranslocoTestingModule.forRoot({
        langs: { en: {} },
        translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
      }),
    ],
    providers: [
      provideHttpClient(withInterceptors([idempotencyKeyInterceptor])),
      provideHttpClientTesting(),
      {
        provide: I18N_OPTIONS,
        useValue: { availableLanguages: ['en'], defaultLanguage: 'en', storageKey: 'test.lang' },
      },
      ...(extra as never[]),
    ],
  });
}

describe('front desk', () => {
  it('check-in asks for a reason when the room is not clean and sends it with a new idempotency key', async () => {
    const close = vi.fn();
    configure([
      {
        provide: MAT_DIALOG_DATA,
        useValue: { reservationId: 'r1', lineId: 'l1', guest: 'Amelia Foster', roomNumber: '208', nights: 2 },
      },
      { provide: MatDialogRef, useValue: { close } },
    ]);
    const fixture = TestBed.createComponent(CheckInDialog);
    const http = TestBed.inject(HttpTestingController);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const submit = () => (element.querySelector('button[type="submit"]') as HTMLButtonElement).click();

    submit();
    const first = http.expectOne('/api/stays');
    expect(first.request.body).toMatchObject({ reservationId: 'r1', lineId: 'l1', overrideReason: null });
    const firstKey = first.request.headers.get('Idempotency-Key');
    expect(firstKey).toBeTruthy();
    first.flush(problem('frontdesk.room_not_ready').body, problem('frontdesk.room_not_ready'));
    await fixture.whenStable();
    expect(element.querySelector('input[formcontrolname="overrideReason"]')).not.toBeNull();

    const input = element.querySelector('input[formcontrolname="overrideReason"]') as HTMLInputElement;
    input.value = 'Guest accepts, room cleaned on arrival';
    input.dispatchEvent(new Event('input'));
    submit();
    const second = http.expectOne('/api/stays');
    expect(second.request.body.overrideReason).toBe('Guest accepts, room cleaned on arrival');
    expect(second.request.headers.get('Idempotency-Key')).not.toBe(firstKey);
    second.flush({ id: 's1', roomNumber: '208' });
    await fixture.whenStable();
    expect(close).toHaveBeenCalledWith(expect.objectContaining({ id: 's1' }));
  });

  it('night audit of a business date that is not over says so and changes nothing', async () => {
    const load = vi.fn().mockResolvedValue(undefined);
    configure([{ provide: BusinessDayStore, useValue: { date: signal('2026-12-15'), failed: signal(false), load } }]);
    const fixture = TestBed.createComponent(NightAuditPage);
    const http = TestBed.inject(HttpTestingController);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;

    (element.querySelector('button') as HTMLButtonElement).click();
    http
      .expectOne('/api/night-audits')
      .flush(problem('frontdesk.night_audit_too_early').body, problem('frontdesk.night_audit_too_early'));
    await fixture.whenStable();

    expect(element.querySelector('[data-testid="audit-message"]')?.textContent).toContain('nightAudit.tooEarly');
    expect(element.querySelector('[data-testid="audit-steps"]')).toBeNull();
    expect(load).not.toHaveBeenCalled();
  });

  it('maps known problem codes to their message and formats typed amounts', () => {
    expect(actionErrorKey({ error: { code: 'reservations.no_availability' } })).toBe(
      'frontDesk.errors.reservations.no_availability',
    );
    expect(actionErrorKey({ error: { code: 'something.else' } })).toBe('frontDesk.errors.general');
    expect(trimAmount('142.0000')).toBe('142');
    expect(trimAmount('12.5000')).toBe('12.5');
  });
});
