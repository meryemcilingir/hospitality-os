import { ReservationResponse, RoomBoardEntry, StayResponse } from '@hos/shared/api-client';
import {
  addDays,
  arrivalsOf,
  compareRoomNumbers,
  conflictsOf,
  inHouseOf,
  nightlyRate,
  readyRooms,
} from './front-desk-model';

const money = (amount: string) => ({ amount, currency: 'EUR' });

function reservation(
  overrides: Partial<ReservationResponse> & { room?: string | null; blockedBy?: string | null },
): ReservationResponse {
  const { room = null, blockedBy = null, ...rest } = overrides;
  return {
    id: 'r1',
    confirmationNumber: 'ABCD2345',
    status: 'Confirmed',
    arrival: '2026-12-14',
    departure: '2026-12-16',
    source: 'Direct',
    booker: { firstName: 'Amelia', lastName: 'Foster', email: null, phone: null, language: 'en', vipLevel: 0 },
    notes: null,
    expectedArrivalTime: null,
    total: money('284.0000'),
    cancellationPenalty: null,
    createdAt: '2026-12-01T10:00:00Z',
    version: 1,
    lines: [
      {
        id: 'l1',
        roomTypeId: 't1',
        roomTypeCode: 'SUP',
        ratePlanId: 'p1',
        ratePlanCode: 'BAR',
        ratePlanName: 'Best available rate',
        mealPlan: 'RoomOnly',
        adults: 2,
        children: 0,
        cancellationPolicy: {} as never,
        total: money('284.0000'),
        nights: [
          { date: '2026-12-14', amount: money('142.0000') },
          { date: '2026-12-15', amount: money('150.0000') },
        ],
        rooms: room
          ? [
              {
                id: 'a1',
                roomId: `room-${room}`,
                roomNumber: room,
                from: '2026-12-14',
                to: '2026-12-16',
                isTypeChange: false,
                blockedBy,
              },
            ]
          : [],
      },
    ],
    ...rest,
  };
}

describe('front desk model', () => {
  it('lists today arrivals with and without a room, earliest expected arrival first', () => {
    const arrivals = arrivalsOf(
      [
        reservation({
          id: 'late',
          booker: { ...reservation({}).booker, lastName: 'Zed' },
          expectedArrivalTime: '19:00:00',
        }),
        reservation({ id: 'early', room: '208', expectedArrivalTime: '15:20:00' }),
        reservation({ id: 'unknown' }),
        reservation({ id: 'tomorrow', arrival: '2026-12-15' }),
        reservation({ id: 'cancelled', status: 'Cancelled' }),
      ],
      '2026-12-14',
    );

    expect(arrivals.map((arrival) => arrival.reservationId)).toEqual(['early', 'late', 'unknown']);
    expect(arrivals[0]).toMatchObject({
      roomNumber: '208',
      expectedArrival: '15:20',
      guest: 'Amelia Foster',
      nights: 2,
    });
    expect(arrivals[1]?.roomId).toBeNull();
  });

  it('pairs in-house stays with their guests and filters by departure', () => {
    const stays = [
      {
        id: 's1',
        reservationId: 'r1',
        roomNumber: '310',
        status: 'InHouse',
        arrival: '2026-12-12',
        expectedDeparture: '2026-12-14',
      },
      {
        id: 's2',
        reservationId: 'r2',
        roomNumber: '204',
        status: 'InHouse',
        arrival: '2026-12-12',
        expectedDeparture: '2026-12-16',
      },
    ] as StayResponse[];
    const reservations = [
      reservation({ id: 'r1' }),
      reservation({
        id: 'r2',
        booker: { ...reservation({}).booker, firstName: 'Daniel', lastName: 'Moore', vipLevel: 1 },
      }),
    ];

    expect(inHouseOf(stays, reservations).map((item) => item.roomNumber)).toEqual(['204', '310']);
    expect(inHouseOf(stays, reservations, '2026-12-14')).toEqual([
      expect.objectContaining({ stayId: 's1', guest: 'Amelia Foster' }),
    ]);
    expect(inHouseOf(stays, reservations).at(0)).toMatchObject({ guest: 'Daniel Moore', vip: true });
  });

  it('reports assigned rooms that are out of order during the stay', () => {
    const conflicts = conflictsOf([
      reservation({ room: '108', blockedBy: 'OutOfOrder' }),
      reservation({ id: 'ok', room: '109' }),
    ]);

    expect(conflicts).toEqual([
      {
        reservationId: 'r1',
        guest: 'Amelia Foster',
        arrival: '2026-12-14',
        roomNumber: '108',
        blockedBy: 'OutOfOrder',
      },
    ]);
  });

  it('offers vacant, clean, in-service rooms that are not promised to an arrival', () => {
    const room = (number: string, overrides: Partial<RoomBoardEntry>) =>
      ({
        roomId: number,
        number,
        occupancy: 'Vacant',
        cleanliness: 'Inspected',
        operational: 'InService',
        arrivalToday: false,
        ...overrides,
      }) as RoomBoardEntry;

    const ready = readyRooms([
      room('1010', {}),
      room('109', { cleanliness: 'Clean' }),
      room('110', { cleanliness: 'Dirty' }),
      room('111', { occupancy: 'Occupied' }),
      room('112', { operational: 'OutOfOrder' }),
      room('113', { arrivalToday: true }),
    ]);

    expect(ready.map((entry) => entry.number)).toEqual(['109', '1010']);
  });

  it('reads the price of a night and adds days to ISO dates', () => {
    expect(nightlyRate(reservation({}), '2026-12-15')).toEqual(money('150.0000'));
    expect(nightlyRate(reservation({}), '2026-12-16')).toBeNull();
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01');
    expect(compareRoomNumbers('99', '100')).toBeLessThan(0);
  });
});
