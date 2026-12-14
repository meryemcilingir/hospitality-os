import { RoomBoardEntry } from '@hos/shared/api-client';

/** A board entry for tests: vacant, clean, in service, floor from the number. */
export function room(number: string, overrides: Partial<RoomBoardEntry> = {}): RoomBoardEntry {
  return {
    roomId: `r-${number}`,
    number,
    floor: Number(number.slice(0, -2)),
    roomTypeId: 't-std',
    roomTypeCode: 'STD',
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
