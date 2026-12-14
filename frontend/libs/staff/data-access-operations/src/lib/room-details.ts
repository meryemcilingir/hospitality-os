import { inject, Injectable } from '@angular/core';
import {
  Api,
  findFolioByStay,
  FolioResponse,
  getReservation,
  getStay,
  MoneyDto,
  StayResponse,
} from '@hos/shared/api-client';
import { AuthStore } from '@hos/shared/auth';
import { sumMoney } from './money';

/** Stay details need `reservations.view`, the folio summary `folio.view`; each part loads only with its permission. */
export const STAY_PERMISSION = 'reservations.view';
export const FOLIO_PERMISSION = 'folio.view';

export interface FolioSummary {
  /** Charges that were not reversed. */
  readonly charges: MoneyDto;
  /** Payments that were not reversed. */
  readonly payments: MoneyDto;
  readonly balance: MoneyDto;
}

export interface RoomStayDetails {
  readonly stay: StayResponse | null;
  readonly folio: FolioSummary | null;
  /** The booker of the stay's reservation (`reservations.view`). */
  readonly guest: string | null;
  readonly vip: boolean;
  /** Price of the night of `date` (the business date), or of the stay's last night when `date` is outside it. */
  readonly nightlyRate: MoneyDto | null;
}

/** Summary of an append-only folio (B-rules): reversed entries and the reversals themselves cancel out. */
export function folioSummary(folio: FolioResponse): FolioSummary {
  const currency = folio.balance.currency;
  const live = folio.entries.filter((entry) => !entry.isReversed && entry.type !== 'Reversal');
  return {
    charges: sumMoney(
      live.filter((entry) => entry.type === 'Charge').map((entry) => entry.amount),
      currency,
    ),
    payments: sumMoney(
      live.filter((entry) => entry.type === 'Payment').map((entry) => entry.amount),
      currency,
    ),
    balance: folio.balance,
  };
}

/** Loads what the selected room panel shows about the in-house stay, within the user's permissions. */
@Injectable({ providedIn: 'root' })
export class RoomDetailsService {
  private readonly api = inject(Api);
  private readonly auth = inject(AuthStore);

  async load(stayId: string, date: string | null = null): Promise<RoomStayDetails> {
    const permissions = this.auth.permissionSet();
    const [stay, folio] = await Promise.all([
      permissions.has(STAY_PERMISSION) ? this.api.invoke(getStay, { id: stayId }).catch(() => null) : null,
      permissions.has(FOLIO_PERMISSION) ? this.api.invoke(findFolioByStay, { stayId }).catch(() => null) : null,
    ]);
    const reservation = stay
      ? await this.api.invoke(getReservation, { id: stay.reservationId }).catch(() => null)
      : null;
    const line = reservation?.lines.find((candidate) => candidate.id === stay?.lineId) ?? reservation?.lines[0];
    const night = line?.nights.find((candidate) => candidate.date === date) ?? line?.nights.at(-1);
    return {
      stay,
      folio: folio ? folioSummary(folio) : null,
      guest: reservation ? `${reservation.booker.firstName} ${reservation.booker.lastName}` : null,
      vip: (reservation?.booker.vipLevel ?? 0) > 0,
      nightlyRate: night?.amount ?? null,
    };
  }
}
