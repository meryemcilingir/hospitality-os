import { RoomBoardEntry } from '@hos/shared/api-client';

/**
 * Pure read-model logic of the Live Room Board (task 2.5): KPIs, housekeeping counts, the attention list, filters and
 * floor grouping, all derived from the board entries (four independent dimensions, ADR-0005). No I/O, unit-tested.
 */

export type Occupancy = 'Vacant' | 'Occupied';
export type Cleanliness = 'Dirty' | 'Cleaning' | 'Clean' | 'Inspected';
export type Operational = 'InService' | 'OutOfOrder' | 'OutOfService';
export type Privacy = 'None' | 'DoNotDisturb' | 'MakeUpRoom';

export const CLEANLINESS_STATES: readonly Cleanliness[] = ['Dirty', 'Cleaning', 'Clean', 'Inspected'];
export const OCCUPANCY_STATES: readonly Occupancy[] = ['Occupied', 'Vacant'];
export const OPERATIONAL_STATES: readonly Operational[] = ['InService', 'OutOfOrder', 'OutOfService'];
export const PRIVACY_STATES: readonly Privacy[] = ['None', 'DoNotDisturb', 'MakeUpRoom'];

export const FLAG_VIP = 'Vip';
export const FLAG_CONFLICT = 'Conflict';

export interface BoardKpis {
  readonly total: number;
  /** Rooms that can be sold today: all rooms minus out of order (out of service stays sellable). */
  readonly sellable: number;
  readonly occupied: number;
  /** Occupied / sellable in percent, `null` without sellable rooms. */
  readonly occupancyPercent: number | null;
  /** Rooms with an assigned arrival today. */
  readonly arrivals: number;
  /** Occupied rooms whose stay is due to leave today. */
  readonly departures: number;
  readonly outOfOrder: number;
  readonly outOfService: number;
}

export function boardKpis(rooms: readonly RoomBoardEntry[]): BoardKpis {
  const total = rooms.length;
  const outOfOrder = rooms.filter((room) => room.operational === 'OutOfOrder').length;
  const sellable = total - outOfOrder;
  const occupied = rooms.filter((room) => room.occupancy === 'Occupied').length;
  return {
    total,
    sellable,
    occupied,
    occupancyPercent: sellable > 0 ? (occupied / sellable) * 100 : null,
    arrivals: rooms.filter((room) => room.arrivalToday).length,
    departures: rooms.filter((room) => room.departureToday).length,
    outOfOrder,
    outOfService: rooms.filter((room) => room.operational === 'OutOfService').length,
  };
}

export interface HousekeepingCounts {
  readonly Dirty: number;
  readonly Cleaning: number;
  readonly Clean: number;
  readonly Inspected: number;
  /** Rooms Housekeeping has not reported yet (cleanliness `null`). */
  readonly notReported: number;
  readonly total: number;
}

export function housekeepingCounts(rooms: readonly RoomBoardEntry[]): HousekeepingCounts {
  const count = (state: Cleanliness) => rooms.filter((room) => room.cleanliness === state).length;
  return {
    Dirty: count('Dirty'),
    Cleaning: count('Cleaning'),
    Clean: count('Clean'),
    Inspected: count('Inspected'),
    notReported: rooms.filter((room) => !room.cleanliness).length,
    total: rooms.length,
  };
}

export type AttentionKind = 'conflict' | 'arrivalDirty' | 'dndDirty' | 'outOfOrder';
export type AttentionSeverity = 'critical' | 'warning' | 'info';

export interface AttentionItem {
  readonly roomId: string;
  readonly number: string;
  readonly kind: AttentionKind;
  readonly severity: AttentionSeverity;
  /** `arrivalDirty`: the guest's expected arrival (`HH:mm`, property time), null when the booking has none. */
  readonly eta: string | null;
  /** `arrivalDirty`: the expected arrival time has passed and the room is still dirty. */
  readonly overdue: boolean;
}

/** The property's wall clock: calendar date (`yyyy-mm-dd`) and time (`HH:mm`) in its time zone. */
export interface PropertyNow {
  readonly date: string;
  readonly time: string;
}

/** `HH:mm` of an ETA from the API (`HH:mm:ss`), null when absent. */
export function etaOf(room: RoomBoardEntry): string | null {
  return room.expectedArrivalTime ? room.expectedArrivalTime.slice(0, 5) : null;
}

/**
 * An arrival is overdue when its ETA has passed on the business date, or the property's calendar already moved past
 * the business date (before the night audit) — the guest was expected yesterday evening.
 */
export function isOverdue(eta: string | null, businessDate: string | null, now: PropertyNow | null): boolean {
  if (!eta || !businessDate || !now) {
    return false;
  }
  return now.date > businessDate || (now.date === businessDate && now.time >= eta);
}

const SEVERITY: Readonly<Record<AttentionKind, AttentionSeverity>> = {
  conflict: 'critical',
  arrivalDirty: 'warning',
  dndDirty: 'info',
  outOfOrder: 'info',
};

const ORDER: readonly AttentionKind[] = ['conflict', 'arrivalDirty', 'dndDirty', 'outOfOrder'];

/**
 * What the front desk should act on, most urgent first: an arrival assigned to a blocked room (M2 conflict), a room
 * due in today that is still dirty (overdue ones first, then by ETA), a dirty room behind Do Not Disturb (housekeeping
 * cannot enter), and rooms out of order. A conflicting room is not listed again as out of order.
 */
export function attentionItems(
  rooms: readonly RoomBoardEntry[],
  businessDate: string | null = null,
  now: PropertyNow | null = null,
): AttentionItem[] {
  const items: AttentionItem[] = [];
  for (const room of rooms) {
    const add = (kind: AttentionKind) => {
      const eta = kind === 'arrivalDirty' ? etaOf(room) : null;
      const overdue = isOverdue(eta, businessDate, now);
      items.push({
        roomId: room.roomId,
        number: room.number ?? '',
        kind,
        severity: overdue ? 'critical' : SEVERITY[kind],
        eta,
        overdue,
      });
    };
    const conflict = room.flags.includes(FLAG_CONFLICT);
    if (conflict) {
      add('conflict');
    }
    if (room.arrivalToday && room.cleanliness === 'Dirty') {
      add('arrivalDirty');
    }
    if (room.privacy === 'DoNotDisturb' && room.cleanliness === 'Dirty') {
      add('dndDirty');
    }
    if (room.operational === 'OutOfOrder' && !conflict) {
      add('outOfOrder');
    }
  }

  return items.sort(
    (a, b) =>
      ORDER.indexOf(a.kind) - ORDER.indexOf(b.kind) ||
      Number(b.overdue) - Number(a.overdue) ||
      (a.eta ?? '99:99').localeCompare(b.eta ?? '99:99') ||
      a.number.localeCompare(b.number, 'en', { numeric: true }),
  );
}

export interface BoardFilter {
  readonly floor: number | null;
  readonly roomTypeId: string | null;
  readonly occupancy: Occupancy | null;
  readonly cleanliness: Cleanliness | null;
  readonly operational: Operational | null;
  readonly privacy: Privacy | null;
}

export const EMPTY_FILTER: BoardFilter = {
  floor: null,
  roomTypeId: null,
  occupancy: null,
  cleanliness: null,
  operational: null,
  privacy: null,
};

export function isFiltered(filter: BoardFilter): boolean {
  return Object.values(filter).some((value) => value !== null);
}

export function matchesFilter(room: RoomBoardEntry, filter: BoardFilter): boolean {
  return (
    (filter.floor === null || room.floor === filter.floor) &&
    (filter.roomTypeId === null || room.roomTypeId === filter.roomTypeId) &&
    (filter.occupancy === null || room.occupancy === filter.occupancy) &&
    (filter.cleanliness === null || room.cleanliness === filter.cleanliness) &&
    (filter.operational === null || room.operational === filter.operational) &&
    (filter.privacy === null || room.privacy === filter.privacy)
  );
}

export interface FloorGroup {
  readonly floor: number | null;
  readonly first: string;
  readonly last: string;
  readonly rooms: readonly RoomBoardEntry[];
}

/** Rooms grouped by floor, top floor first (as a rack is read), rooms in number order. */
export function floorsOf(rooms: readonly RoomBoardEntry[]): FloorGroup[] {
  const groups = new Map<number | null, RoomBoardEntry[]>();
  for (const room of sortRooms(rooms)) {
    const list = groups.get(room.floor) ?? [];
    list.push(room);
    groups.set(room.floor, list);
  }

  return [...groups.entries()]
    .sort(([a], [b]) => (b ?? -Infinity) - (a ?? -Infinity))
    .map(([floor, list]) => ({
      floor,
      first: list[0]?.number ?? '',
      last: list[list.length - 1]?.number ?? '',
      rooms: list,
    }));
}

export interface RoomTypeOption {
  readonly id: string;
  readonly code: string;
}

export function roomTypesOf(rooms: readonly RoomBoardEntry[]): RoomTypeOption[] {
  const types = new Map<string, string>();
  for (const room of rooms) {
    if (room.roomTypeId) {
      types.set(room.roomTypeId, room.roomTypeCode ?? '');
    }
  }
  return [...types.entries()].map(([id, code]) => ({ id, code })).sort((a, b) => a.code.localeCompare(b.code));
}

export function sortRooms(rooms: readonly RoomBoardEntry[]): RoomBoardEntry[] {
  return [...rooms].sort(
    (a, b) =>
      (a.floor ?? Number.MAX_SAFE_INTEGER) - (b.floor ?? Number.MAX_SAFE_INTEGER) ||
      (a.number ?? '').localeCompare(b.number ?? '', 'en', { numeric: true }),
  );
}

/**
 * Applies changed entries to the board by room: an entry replaces the current one only when its sequence is higher,
 * so a late full load or a duplicate hint never moves a room back in time. Returns the merged rooms and the ids that
 * actually changed (for the live highlight).
 */
export function mergeRooms(
  current: Readonly<Record<string, RoomBoardEntry>>,
  incoming: readonly RoomBoardEntry[],
): { rooms: Record<string, RoomBoardEntry>; changed: string[] } {
  const rooms = { ...current };
  const changed: string[] = [];
  for (const entry of incoming) {
    const existing = rooms[entry.roomId];
    if (!existing || entry.sequence > existing.sequence) {
      rooms[entry.roomId] = entry;
      if (existing) {
        changed.push(entry.roomId);
      }
    }
  }
  return { rooms, changed };
}
