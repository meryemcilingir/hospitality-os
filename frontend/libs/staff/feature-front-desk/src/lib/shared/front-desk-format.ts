import { inject, Injectable } from '@angular/core';
import { MoneyDto } from '@hos/shared/api-client';
import { LanguageService } from '@hos/shared/i18n';
import { formatDate, formatMoney, nightsBetween } from '@hos/shared/util';

/** Dates, nights and money in the user's language for the front desk pages (IBM Plex Mono via `data-text`). */
@Injectable({ providedIn: 'root' })
export class FrontDeskFormat {
  private readonly languages = inject(LanguageService);

  date(iso: string | null | undefined, options?: { weekday?: boolean; year?: boolean }): string {
    return iso ? formatDate(iso, this.languages.current(), options) : '—';
  }

  money(money: MoneyDto | null | undefined): string {
    return money ? formatMoney(money.amount, money.currency, this.languages.current()) : '—';
  }

  nights(from: string, to: string): number {
    return nightsBetween(from, to);
  }
}
