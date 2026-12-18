import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { LanguageService } from '@hos/shared/i18n';
import { NotificationsStore } from '@hos/staff/data-access-notifications';
import { BusinessDayStore } from '@hos/staff/data-access-operations';
import { NotificationBellComponent } from './notification-bell.component';

describe('NotificationBellComponent', () => {
  function render(unread: number): HTMLButtonElement {
    TestBed.configureTestingModule({
      imports: [
        TranslocoTestingModule.forRoot({
          langs: { en: { notifications: { bell: 'Notifications', bellUnread: 'Notifications, {{ count }} unread' } } },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        }),
      ],
      providers: [
        provideRouter([]),
        {
          provide: NotificationsStore,
          useValue: { unread: signal(unread), items: signal([]), arrived: signal(false) },
        },
        { provide: BusinessDayStore, useValue: { timeZoneId: signal('Europe/Istanbul') } },
        { provide: LanguageService, useValue: { current: signal('en') } },
      ],
    });
    const fixture = TestBed.createComponent(NotificationBellComponent);
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).querySelector(
      '[data-testid="notification-bell"]',
    ) as HTMLButtonElement;
  }

  it('names_the_unread_count_it_shows', () => {
    const bell = render(4);

    expect(bell.querySelector('[data-testid="notification-count"]')?.textContent?.trim()).toBe('4');
    expect(bell.getAttribute('aria-label')).toBe('Notifications, 4 unread');
  });

  it('more_than_nine_unread_shows_9_plus_and_its_name_contains_the_same_text', () => {
    const bell = render(12);

    expect(bell.querySelector('[data-testid="notification-count"]')?.textContent?.trim()).toBe('9+');
    expect(bell.getAttribute('aria-label')).toBe('Notifications, 9+ unread');
  });

  it('nothing_unread_shows_no_count', () => {
    const bell = render(0);

    expect(bell.querySelector('[data-testid="notification-count"]')).toBeNull();
    expect(bell.getAttribute('aria-label')).toBe('Notifications');
  });
});
