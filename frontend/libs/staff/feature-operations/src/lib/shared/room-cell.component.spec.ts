import { TestBed } from '@angular/core/testing';
import { RoomBoardEntry } from '@hos/shared/api-client';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { RoomCellComponent } from './room-cell.component';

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

/** Design rule "colour = meaning" (design-tokens.md §6): quiet normal states, one cell height, corner marks. */
describe('RoomCellComponent', () => {
  function render(entry: RoomBoardEntry): HTMLButtonElement {
    TestBed.configureTestingModule({
      imports: [
        TranslocoTestingModule.forRoot({
          langs: { en: { 'board.cleanliness.short.Clean': 'Clean', 'board.cleanliness.short.Dirty': 'Dirty' } },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        }),
      ],
    });
    const fixture = TestBed.createComponent(RoomCellComponent);
    fixture.componentRef.setInput('room', entry);
    fixture.detectChanges();
    return fixture.nativeElement.querySelector('button');
  }

  it('a_clean_room_is_quiet_neutral_stripe_and_muted_label', () => {
    const cell = render(room('302', { occupancy: 'Occupied', cleanliness: 'Clean' }));

    expect(cell.className).toContain('border-s-hos-border');
    expect(cell.className).not.toContain('clean-clean');
    expect(cell.className).not.toContain('ops-ooo-bg');
    expect(cell.querySelector('.text-hos-text-muted')?.textContent).toContain('Clean');
  });

  it('dirty_is_stripe_icon_and_label_without_a_filled_background', () => {
    const cell = render(room('208', { cleanliness: 'Dirty' }));

    expect(cell.className).toContain('border-s-hos-clean-dirty-indicator');
    expect(cell.className).toContain('bg-hos-occupancy-vacant-bg');
    expect(cell.querySelector('.text-hos-clean-dirty')?.textContent).toContain('Dirty');
  });

  it('only_out_of_order_fills_the_cell', () => {
    expect(render(room('108', { operational: 'OutOfOrder' })).className).toContain('bg-hos-ops-ooo-bg');
    TestBed.resetTestingModule();
    expect(render(room('213', { operational: 'OutOfService' })).className).not.toContain('ops-oos-bg');
  });

  it('every_cell_has_four_fixed_lines_and_flags_are_corner_icons', () => {
    const plain = render(room('101'));
    const lines = plain.className;
    TestBed.resetTestingModule();
    const busy = render(
      room('204', { arrivalToday: true, departureToday: true, flags: ['Vip', 'Conflict'], privacy: 'DoNotDisturb' }),
    );

    expect(lines).toContain('grid-rows-[20px_16px_16px_16px]');
    expect(busy.className).toContain('grid-rows-[20px_16px_16px_16px]');
    expect(busy.querySelectorAll(':scope > span:not(.sr-only)')).toHaveLength(4);
    expect([...busy.querySelectorAll('[data-corner]')].map((icon) => icon.getAttribute('data-corner'))).toEqual([
      'conflict',
      'vip',
      'DoNotDisturb',
      'due-in',
      'due-out',
    ]);
    expect(busy.getAttribute('title')).toBe(busy.querySelector('.sr-only')?.textContent?.trim());
  });
});
