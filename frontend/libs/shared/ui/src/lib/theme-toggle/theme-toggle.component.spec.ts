import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { THEME_OPTIONS } from '@hos/shared/design-tokens';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { IconComponent } from '../icon/icon.component';
import { ThemeToggleComponent } from './theme-toggle.component';

describe('ThemeToggleComponent', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      imports: [
        TranslocoTestingModule.forRoot({
          langs: { en: { ui: { theme: { toDark: 'Switch to dark theme', toLight: 'Switch to light theme' } } } },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        }),
      ],
      providers: [{ provide: THEME_OPTIONS, useValue: { storageKey: 'test.toggle' } }],
    });
  });

  afterEach(() => {
    delete TestBed.inject(DOCUMENT).documentElement.dataset['theme'];
  });

  it('switches_the_document_theme_and_names_the_next_action', async () => {
    localStorage.setItem('test.toggle', 'light');
    const fixture = TestBed.createComponent(ThemeToggleComponent);
    await fixture.whenStable();
    const button = (fixture.nativeElement as HTMLElement).querySelector('button');
    const root = TestBed.inject(DOCUMENT).documentElement;

    expect(root.dataset['theme']).toBe('light');
    expect(button?.getAttribute('aria-label')).toBe('Switch to dark theme');

    button?.click();
    await fixture.whenStable();

    expect(root.dataset['theme']).toBe('dark');
    expect(button?.getAttribute('aria-label')).toBe('Switch to light theme');
  });
});

describe('IconComponent', () => {
  it('is_decorative_and_keeps_the_ligature_out_of_the_text', async () => {
    const fixture = TestBed.createComponent(IconComponent);
    fixture.componentRef.setInput('name', 'cleaning_services');
    fixture.componentRef.setInput('variant', 'critical');
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;

    expect(host.getAttribute('aria-hidden')).toBe('true');
    expect(host.dataset['icon']).toBe('cleaning_services');
    expect(host.dataset['variant']).toBe('critical');
    expect(host.textContent).toBe('');
  });
});
