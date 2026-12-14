import { ChangeDetectionStrategy, Component, computed, inject, input, output, resource } from '@angular/core';
import { RouterLink } from '@angular/router';
import { RoomBoardEntry } from '@hos/shared/api-client';
import { LanguageService, TranslocoPipe } from '@hos/shared/i18n';
import { IconComponent, MatIconButton } from '@hos/shared/ui';
import { formatDate, formatMoney, nightsBetween } from '@hos/shared/util';
import { BusinessDayStore, FLAG_CONFLICT, FLAG_VIP, RoomDetailsService } from '@hos/staff/data-access-operations';
import {
  CLEANLINESS_ICON,
  CLEANLINESS_TEXT,
  cleanlinessKey,
  OPERATIONAL_ICON,
  PRIVACY_ICON,
  PRIVACY_TEXT,
} from './room-state';

/**
 * Details of the selected room: its four dimensions and today's flags from the board, and — for an occupied room —
 * the guest, the stay dates, tonight's rate (`reservations.view`) and the folio balance (`folio.view`), each shown only
 * with its permission, with a link to the stay and its folio.
 */
@Component({
  selector: 'hos-room-panel',
  imports: [TranslocoPipe, RouterLink, IconComponent, MatIconButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    @if (room(); as room) {
      <div class="flex items-start gap-2">
        <h2 class="m-0 flex-1 text-hos-lg font-semibold" [attr.id]="headingId()">
          {{ 'board.room' | transloco: { number: room.number } }}
          <span class="font-normal text-hos-text-secondary"
            >— {{ 'board.occupancy.' + room.occupancy | transloco }}</span
          >
        </h2>
        @if (closable()) {
          <button
            mat-icon-button
            type="button"
            [attr.aria-label]="'roomPanel.close' | transloco"
            (click)="closed.emit()"
          >
            <hos-icon name="close" />
          </button>
        }
      </div>

      <ul class="m-0 mt-3 flex list-none flex-wrap gap-1.5 p-0">
        <li class="status-inline rounded-hos-pill border border-hos-border px-2 py-0.5" [class]="cleanlinessText()">
          <hos-icon [name]="cleanlinessIcon()" size="sm" variant="status" />{{
            'board.cleanliness.' + cleanliness() | transloco
          }}
        </li>
        <li
          class="status-inline rounded-hos-pill border px-2 py-0.5"
          [class]="
            room.operational === 'OutOfOrder'
              ? 'critical-status'
              : room.operational === 'OutOfService'
                ? 'border-hos-ops-oos-border text-hos-ops-oos'
                : 'border-hos-border text-hos-text-secondary'
          "
        >
          <hos-icon
            [name]="operationalIcon()"
            size="sm"
            [variant]="room.operational === 'OutOfOrder' ? 'critical' : 'status'"
          />{{ 'board.operational.' + room.operational | transloco }}
        </li>
        @if (room.privacy !== 'None') {
          <li class="status-inline rounded-hos-pill border border-hos-border px-2 py-0.5" [class]="privacyText()">
            <hos-icon [name]="privacyIcon()" size="sm" variant="status" />{{
              'board.privacy.' + room.privacy | transloco
            }}
          </li>
        }
        @if (room.arrivalToday) {
          <li class="status-inline rounded-hos-pill border border-hos-border px-2 py-0.5 text-hos-text-secondary">
            <hos-icon name="login" size="sm" variant="status" />{{ 'board.dueInToday' | transloco }}
          </li>
        }
        @if (room.departureToday) {
          <li class="status-inline rounded-hos-pill border border-hos-border px-2 py-0.5 text-hos-text-secondary">
            <hos-icon name="logout" size="sm" variant="status" />{{ 'board.dueOutToday' | transloco }}
          </li>
        }
        @if (vip()) {
          <li class="status-inline rounded-hos-pill border border-hos-border px-2 py-0.5 text-hos-text-secondary">
            <hos-icon name="star" size="sm" variant="status" />{{ 'board.flags.vip' | transloco }}
          </li>
        }
      </ul>

      @if (conflict()) {
        <p class="critical-status mt-3 mb-0 flex items-start gap-2 px-3 py-2 text-hos-sm" role="note">
          <hos-icon name="warning" size="sm" variant="critical" class="mt-0.5" />
          <span>{{ 'roomPanel.conflict' | transloco }}</span>
        </p>
      }

      <dl class="m-0 mt-4 grid grid-cols-[auto_1fr] gap-x-6 gap-y-2 text-hos-sm">
        <dt class="text-hos-text-muted">{{ 'roomPanel.roomType' | transloco }}</dt>
        <dd class="m-0 data-text">{{ room.roomTypeCode ?? '—' }}</dd>
        <dt class="text-hos-text-muted">{{ 'roomPanel.floor' | transloco }}</dt>
        <dd class="m-0 data-text">{{ room.floor ?? '—' }}</dd>

        @if (room.stayId && !details.isLoading() && !details.error()) {
          @if (details.value(); as value) {
            @if (value.guest; as guest) {
              <dt class="text-hos-text-muted">{{ 'roomPanel.guest' | transloco }}</dt>
              <dd class="m-0 font-medium" data-testid="room-panel-guest">
                {{ guest }}
                @if (value.vip) {
                  <span class="status-inline ms-1 text-hos-xs text-hos-text-secondary"
                    ><hos-icon name="star" size="sm" variant="status" />{{ 'board.flags.vip' | transloco }}</span
                  >
                }
              </dd>
            }
            @if (value.stay; as stay) {
              <dt class="text-hos-text-muted">{{ 'roomPanel.stay' | transloco }}</dt>
              <dd class="m-0 data-text">
                {{ date(stay.arrival) }} – {{ date(stay.expectedDeparture) }}
                <span class="font-sans text-hos-text-secondary">
                  ({{
                    nightsLabel(stay.arrival, stay.expectedDeparture)
                      | transloco: { count: nights(stay.arrival, stay.expectedDeparture) }
                  }})
                </span>
              </dd>
            }
            @if (value.nightlyRate; as rate) {
              <dt class="text-hos-text-muted">{{ 'roomPanel.nightlyRate' | transloco }}</dt>
              <dd class="m-0 data-text" data-testid="room-panel-rate">{{ money(rate.amount, rate.currency) }}</dd>
            }
            @if (value.folio; as folio) {
              <dt class="font-medium">{{ 'roomPanel.balance' | transloco }}</dt>
              <dd class="m-0 data-text font-semibold" data-testid="room-panel-balance">
                {{ money(folio.balance.amount, folio.balance.currency) }}
              </dd>
            }
          }
        }
      </dl>
      @if (room.stayId && details.value()?.stay) {
        <a
          [routerLink]="['/stays', room.stayId]"
          class="mt-3 inline-flex items-center gap-1 text-hos-sm font-medium text-hos-text-secondary hover:text-hos-text-primary"
          >{{ 'roomPanel.openStay' | transloco }}<hos-icon name="chevron_right" size="sm"
        /></a>
      }
      <!-- Status lines stay outside the list: a <dl> holds only term/description pairs. -->
      @if (room.stayId && details.isLoading()) {
        <p class="m-0 mt-2 text-hos-sm text-hos-text-muted" role="status">{{ 'roomPanel.loading' | transloco }}</p>
      } @else if (room.stayId && details.error()) {
        <p class="m-0 mt-2 text-hos-sm text-hos-danger" role="alert">{{ 'roomPanel.loadFailed' | transloco }}</p>
      }
    } @else {
      <div class="flex flex-col items-center gap-2 py-8 text-center text-hos-text-muted">
        <hos-icon name="meeting_room" size="lg" />
        <p class="m-0 text-hos-sm">{{ 'roomPanel.empty' | transloco }}</p>
      </div>
    }
  `,
})
export class RoomPanelComponent {
  readonly room = input<RoomBoardEntry | null>(null);
  readonly closable = input(false);
  readonly headingId = input<string | null>(null);
  readonly closed = output<void>();

  private readonly languages = inject(LanguageService);
  private readonly service = inject(RoomDetailsService);
  private readonly businessDay = inject(BusinessDayStore);

  /** Reloads when the room's stay changes (check-in, check-out, room move); `undefined` = nothing to load. */
  protected readonly details = resource({
    params: () => this.room()?.stayId ?? undefined,
    loader: ({ params }) => this.service.load(params, this.businessDay.date()),
  });

  protected readonly cleanliness = computed(() => (this.room() ? cleanlinessKey(this.room() as RoomBoardEntry) : ''));
  protected readonly cleanlinessIcon = computed(() => CLEANLINESS_ICON[this.cleanliness()] ?? 'help');
  protected readonly cleanlinessText = computed(() => CLEANLINESS_TEXT[this.cleanliness()] ?? 'text-hos-text-muted');
  protected readonly operationalIcon = computed(
    () => OPERATIONAL_ICON[this.room()?.operational ?? ''] ?? 'check_circle',
  );
  protected readonly privacyIcon = computed(() => PRIVACY_ICON[this.room()?.privacy ?? ''] ?? 'remove');
  protected readonly privacyText = computed(() => PRIVACY_TEXT[this.room()?.privacy ?? ''] ?? '');
  protected readonly vip = computed(() => this.room()?.flags.includes(FLAG_VIP) ?? false);
  protected readonly conflict = computed(() => this.room()?.flags.includes(FLAG_CONFLICT) ?? false);

  protected date(iso: string): string {
    return formatDate(iso, this.languages.current(), { year: false });
  }

  protected nights(from: string, to: string): number {
    return nightsBetween(from, to);
  }

  protected nightsLabel(from: string, to: string): string {
    return nightsBetween(from, to) === 1 ? 'roomPanel.night' : 'roomPanel.nights';
  }

  protected money(amount: string, currency: string): string {
    return formatMoney(amount, currency, this.languages.current());
  }
}
