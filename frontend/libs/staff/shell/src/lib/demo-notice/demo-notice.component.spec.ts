import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { DemoNoticeComponent } from './demo-notice.component';

const text = 'Sample data that resets every 3 hours. Please do not enter real personal data.';

describe('DemoNoticeComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [
        TranslocoTestingModule.forRoot({
          langs: { en: { demoNotice: { label: 'Demo:', text } } },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        }),
      ],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
  });

  async function render(answer: { demo: boolean } | 'error'): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(DemoNoticeComponent);
    const http = TestBed.inject(HttpTestingController);
    const request = http.expectOne((candidate) => candidate.url.endsWith('/api/deployment'));
    if (answer === 'error') {
      request.flush(null, { status: 503, statusText: 'Unavailable' });
    } else {
      request.flush(answer);
    }

    await fixture.whenStable();
    fixture.detectChanges();
    http.verify();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows_the_permanent_notice_in_the_hosted_demo', async () => {
    const element = await render({ demo: true });

    const note = element.querySelector('[role="note"]');
    expect(note?.textContent).toContain('Demo:');
    expect(note?.textContent).toContain(text);
  });

  it('shows_nothing_outside_the_demo', async () => {
    const element = await render({ demo: false });

    expect(element.querySelector('[role="note"]')).toBeNull();
  });

  it('shows_nothing_when_the_deployment_cannot_be_read', async () => {
    const element = await render('error');

    expect(element.querySelector('[role="note"]')).toBeNull();
  });
});
