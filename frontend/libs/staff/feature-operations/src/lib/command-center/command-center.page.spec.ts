import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FrontDeskStore } from '@hos/staff/data-access-front-desk';
import { provideRouter } from '@angular/router';
import { RoomBoardEntry } from '@hos/shared/api-client';
import { AuthStore } from '@hos/shared/auth';
import { I18N_OPTIONS } from '@hos/shared/i18n';
import {
  attentionItems,
  boardKpis,
  BusinessDayStore,
  floorsOf,
  housekeepingCounts,
  RoomBoardStore,
  TimelineStore,
} from '@hos/staff/data-access-operations';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { CommandCenterPage } from './command-center.page';

function room(number: string, overrides: Partial<RoomBoardEntry> = {}): RoomBoardEntry {
  return {
    roomId: `r-${number}`,
    number,
    floor: Number(number.slice(0, -2)),
    roomTypeId: 't',
    roomTypeCode: 'DLX',
    occupancy: 'Vacant',
    cleanliness: 'Clean',
    operational: 'InService',
    privacy: 'None',
    stayId: null,
    arrivalToday: false,
    departureToday: false,
    flags: [],
    sequence: 1,
    ...overrides,
  };
}

describe('CommandCenterPage', () => {
  const permissions = signal(new Set<string>());

  const frontDesk = { status: signal('idle'), arrivals: signal<unknown[]>([]), unassignedArrivals: signal(0) };

  function setup(rooms: RoomBoardEntry[]) {
    TestBed.configureTestingModule({
      imports: [
        TranslocoTestingModule.forRoot({
          langs: { en: {} },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        }),
      ],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: I18N_OPTIONS,
          useValue: { availableLanguages: ['en'], defaultLanguage: 'en', storageKey: 'test.lang' },
        },
        {
          provide: AuthStore,
          useValue: { permissionSet: permissions, currentProperty: () => ({ id: 'p-1', name: 'Hotel' }) },
        },
        {
          provide: RoomBoardStore,
          useValue: {
            status: signal('ready'),
            rooms: signal(Object.fromEntries(rooms.map((item) => [item.roomId, item]))),
            pulses: signal({}),
            floors: signal(floorsOf(rooms)),
            kpis: signal(boardKpis(rooms)),
            housekeeping: signal(housekeepingCounts(rooms)),
            attention: signal(attentionItems(rooms)),
            load: vi.fn(),
          },
        },
        {
          provide: TimelineStore,
          useValue: { status: signal('ready'), entries: signal([]), fresh: signal([]), load: vi.fn() },
        },
        { provide: BusinessDayStore, useValue: { timeZoneId: signal('Europe/Istanbul'), date: signal('2026-12-14') } },
        { provide: FrontDeskStore, useValue: frontDesk },
      ],
    });
  }

  it('shows_the_board_parts_only_with_hk_board_view', async () => {
    permissions.set(new Set());
    setup([room('101')]);
    const fixture = TestBed.createComponent(CommandCenterPage);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('hos-room-rack')).toBeNull();
    expect(element.querySelector('hos-empty-state')).not.toBeNull();
  });

  it('kpis_rack_attention_and_the_selected_room_come_from_the_board', async () => {
    permissions.set(new Set(['hk.board.view']));
    setup([
      room('101', { occupancy: 'Occupied' }),
      room('102', { arrivalToday: true, cleanliness: 'Dirty' }),
      room('103', { operational: 'OutOfOrder' }),
    ]);
    const fixture = TestBed.createComponent(CommandCenterPage);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('[data-testid="kpi-occupancy"]')?.textContent).toContain('50.0%');
    expect(element.querySelectorAll('hos-room-cell')).toHaveLength(3);
    expect(element.querySelector('[data-kind="arrivalDirty"]')?.textContent).toContain('102');
    // No timeline without timeline.view.
    expect(element.textContent).not.toContain('commandCenter.timeline.title');

    (element.querySelector('[data-room="101"]') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(element.querySelector('[data-room="101"]')?.getAttribute('aria-pressed')).toBe('true');
    expect(element.querySelector('[data-testid="selected-room"] h2')?.textContent).toContain('board.room');
  });

  it('expected_arrivals_count_every_arriving_reservation_also_those_without_a_room', async () => {
    permissions.set(new Set(['hk.board.view']));
    setup([room('102', { arrivalToday: true })]);
    const fixture = TestBed.createComponent(CommandCenterPage);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    // Before the front desk list is loaded, the board's count (arrivals with a room).
    expect(element.querySelector('[data-testid="kpi-arrivals"] dd')?.textContent).toContain('1');

    frontDesk.arrivals.set([{}, {}, {}]);
    frontDesk.unassignedArrivals.set(2);
    frontDesk.status.set('ready');
    await fixture.whenStable();

    expect(element.querySelector('[data-testid="kpi-arrivals"] dd span')?.textContent?.trim()).toBe('3');
    expect(element.querySelector('[data-testid="kpi-arrivals-unassigned"]')).not.toBeNull();
  });
});
