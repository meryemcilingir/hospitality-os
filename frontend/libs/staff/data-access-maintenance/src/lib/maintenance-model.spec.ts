import { OperationalPeriodResponse, RoomConflictResponse } from '@hos/shared/api-client';
import { blockRows, placeOf } from './maintenance-model';

function period(
  id: string,
  from: string,
  overrides: Partial<OperationalPeriodResponse> = {},
): OperationalPeriodResponse {
  return {
    id,
    roomId: `r-${id}`,
    roomNumber: id,
    state: 'OutOfOrder',
    from,
    to: null,
    reason: 'Repair',
    workOrderId: null,
    createdAt: '2026-12-12T09:00:00Z',
    returnedAt: null,
    workOrderCompleted: false,
    prolonged: false,
    days: 0,
    ...overrides,
  };
}

function conflict(periodId: string): RoomConflictResponse {
  return {
    reservationId: `res-${periodId}`,
    confirmationNumber: 'ABC23456',
    lineId: `line-${periodId}`,
    roomId: `r-${periodId}`,
    roomNumber: periodId,
    from: '2026-12-13',
    to: '2026-12-15',
    periodId,
    blockedBy: 'OutOfOrder',
  };
}

describe('maintenance model', () => {
  it('blocks_needing_a_decision_come_first_then_those_with_conflicts_then_by_date', () => {
    const rows = blockRows(
      [
        period('101', '2026-12-10'),
        period('108', '2026-12-12'),
        period('213', '2026-12-14', { state: 'OutOfService', prolonged: true }),
        period('312', '2026-12-11', { workOrderCompleted: true }),
      ],
      [conflict('108')],
    );

    expect(rows.map((row) => row.period.id)).toEqual(['312', '213', '108', '101']);
    expect(rows[2]?.conflicts.map((item) => item.confirmationNumber)).toEqual(['ABC23456']);
    expect(rows[3]?.conflicts).toEqual([]);
  });

  it('a_work_order_is_placed_by_room_else_by_location', () => {
    expect(placeOf({ roomNumber: '204', location: null })).toBe('204');
    expect(placeOf({ roomNumber: null, location: 'Lobby' })).toBe('Lobby');
  });
});
