import { MoneyDto } from '@hos/shared/api-client';

/** Money amounts are decimal strings on the wire (conventions.md §3); sums are exact in 1/10 000 units, never floats. */
const SCALE = 4;

function toUnits(amount: string): bigint {
  const [whole = '0', fraction = ''] = amount.trim().split('.');
  const negative = whole.startsWith('-');
  const digits = BigInt(`${whole.replace('-', '')}${fraction.padEnd(SCALE, '0').slice(0, SCALE)}`);
  return negative ? -digits : digits;
}

function fromUnits(units: bigint): string {
  const negative = units < 0n;
  const text = (negative ? -units : units).toString().padStart(SCALE + 1, '0');
  return `${negative ? '-' : ''}${text.slice(0, -SCALE)}.${text.slice(-SCALE)}`;
}

/** Exact sum of amounts in one currency (zero for an empty list). */
export function sumMoney(amounts: readonly MoneyDto[], currency: string): MoneyDto {
  const total = amounts.reduce((sum, money) => sum + toUnits(money.amount), 0n);
  return { amount: fromUnits(total), currency };
}
