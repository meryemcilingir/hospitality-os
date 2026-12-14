import { BookerDto, MoneyDto, ReservationResponse, RoomBoardEntry, StayResponse } from '@hos/shared/api-client';

/**
 * Pure read-model logic of the front desk (task 1.13): today's arrivals (with and without a room), departures, in-house
 * guests, conflicts and rooms ready to sell. No I/O, unit-tested.
 */

export interface ArrivalItem {
  readonly reservationId: string;
  readonly lineId: string;
  readonly confirmationNumber: string;
  readonly guest: string;
  readonly vip: boolean;
  readonly roomTypeCode: string | null;
  readonly roomId: string | null;
  readonly roomNumber: string | null;
  /** `HH:mm` in the property's time, when the guest told us. */
  readonly expectedArrival: string | null;
  readonly nights: number;
  readonly adults: number;
  readonly children: number;
  /** The assigned room is out of order/service during the stay (M2). */
  readonly blockedBy: string | null;
}

export interface InHouseItem {
  readonly stayId: string;
  readonly reservationId: string;
  readonly guest: string;
  readonly vip: boolean;
  readonly roomNumber: string | null;
  readonly arrival: string;
  readonly departure: string;
}

export interface ConflictItem {
  readonly reservationId: string;
  readonly guest: string;
  readonly arrival: string;
  readonly roomNumber: string | null;
  readonly blockedBy: string;
}

export function guestName(booker: BookerDto): string {
  return `${booker.firstName} ${booker.lastName}`.trim();
}

/** `15:20:00` → `15:20`. */
export function shortTime(time: string | null | undefined): string | null {
  return time ? time.slice(0, 5) : null;
}

/** One entry per reservation line arriving on `date`, earliest expected arrival first, then by guest name. */
export function arrivalsOf(reservations: readonly ReservationResponse[], date: string): ArrivalItem[] {
  return reservations
    .filter((reservation) => reservation.arrival === date && reservation.status === 'Confirmed')
    .flatMap((reservation) =>
      reservation.lines.map((line) => {
        const segment = line.rooms.at(-1) ?? null;
        return {
          reservationId: reservation.id,
          lineId: line.id,
          confirmationNumber: reservation.confirmationNumber,
          guest: guestName(reservation.booker),
          vip: reservation.booker.vipLevel > 0,
          roomTypeCode: line.roomTypeCode ?? null,
          roomId: segment?.roomId ?? null,
          roomNumber: segment?.roomNumber ?? null,
          expectedArrival: shortTime(reservation.expectedArrivalTime),
          nights: line.nights.length,
          adults: line.adults,
          children: line.children,
          blockedBy: segment?.blockedBy ?? null,
        };
      }),
    )
    .sort(
      (a, b) =>
        (a.expectedArrival ?? '99:99').localeCompare(b.expectedArrival ?? '99:99') || a.guest.localeCompare(b.guest),
    );
}

/** In-house stays with their guest (from the reservation), by room number; `departure` limits to stays leaving then. */
export function inHouseOf(
  stays: readonly StayResponse[],
  reservations: readonly ReservationResponse[],
  departure?: string,
): InHouseItem[] {
  const byId = new Map(reservations.map((reservation) => [reservation.id, reservation]));
  return stays
    .filter((stay) => stay.status === 'InHouse' && (!departure || stay.expectedDeparture === departure))
    .map((stay) => {
      const reservation = byId.get(stay.reservationId);
      return {
        stayId: stay.id,
        reservationId: stay.reservationId,
        guest: reservation ? guestName(reservation.booker) : '',
        vip: (reservation?.booker.vipLevel ?? 0) > 0,
        roomNumber: stay.roomNumber ?? null,
        arrival: stay.arrival,
        departure: stay.expectedDeparture,
      };
    })
    .sort((a, b) => compareRoomNumbers(a.roomNumber, b.roomNumber));
}

/** Reservations whose assigned room is out of order or out of service during the stay (M2), earliest first. */
export function conflictsOf(reservations: readonly ReservationResponse[]): ConflictItem[] {
  return reservations
    .filter((reservation) => reservation.status === 'Confirmed')
    .flatMap((reservation) =>
      reservation.lines.flatMap((line) =>
        line.rooms
          .filter((segment) => segment.blockedBy)
          .map((segment) => ({
            reservationId: reservation.id,
            guest: guestName(reservation.booker),
            arrival: reservation.arrival,
            roomNumber: segment.roomNumber ?? null,
            blockedBy: segment.blockedBy as string,
          })),
      ),
    )
    .sort((a, b) => a.arrival.localeCompare(b.arrival) || a.guest.localeCompare(b.guest));
}

/** Vacant, in-service rooms that are clean or inspected and not promised to an arrival today. */
export function readyRooms(rooms: readonly RoomBoardEntry[]): RoomBoardEntry[] {
  return rooms
    .filter(
      (room) =>
        room.occupancy === 'Vacant' &&
        room.operational === 'InService' &&
        (room.cleanliness === 'Clean' || room.cleanliness === 'Inspected') &&
        !room.arrivalToday,
    )
    .sort((a, b) => compareRoomNumbers(a.number ?? null, b.number ?? null));
}

/** The price of the night `date` of the reservation's first line, or `null` outside the stay. */
export function nightlyRate(reservation: ReservationResponse, date: string): MoneyDto | null {
  return reservation.lines[0]?.nights.find((night) => night.date === date)?.amount ?? null;
}

export function compareRoomNumbers(a: string | null, b: string | null): number {
  if (a === b) {
    return 0;
  }
  if (a === null) {
    return 1;
  }
  if (b === null) {
    return -1;
  }
  return a.length - b.length || a.localeCompare(b);
}

/** ISO date plus `days`. */
export function addDays(isoDate: string, days: number): string {
  const date = new Date(`${isoDate}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
}
