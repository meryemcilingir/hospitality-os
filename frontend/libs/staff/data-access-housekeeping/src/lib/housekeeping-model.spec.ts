import { CleaningTaskResponse } from '@hos/shared/api-client';
import { hhmm, myTaskGroups, supervisorGroups } from './housekeeping-model';

function task(id: string, overrides: Partial<CleaningTaskResponse> = {}): CleaningTaskResponse {
  return {
    id,
    roomId: `r-${id}`,
    roomNumber: id,
    type: 'Departure',
    status: 'Open',
    assigneeId: null,
    priorityScore: 50,
    arrivalToday: false,
    expectedArrivalTime: null,
    dueBy: null,
    stayId: null,
    businessDate: '2026-12-12',
    notes: null,
    roomCleanliness: 'Dirty',
    awaitingInspection: false,
    createdAt: '2026-12-12T09:00:00Z',
    startedAt: null,
    completedAt: null,
    ...overrides,
  };
}

describe('housekeeping model', () => {
  it('my_tasks_put_the_task_in_progress_first_then_mine_then_the_ones_to_claim_in_server_order', () => {
    const tasks = [
      task('208', { arrivalToday: true, expectedArrivalTime: '13:00:00' }),
      task('301', { assigneeId: 'me', status: 'Assigned' }),
      task('102', { assigneeId: 'me', status: 'InProgress' }),
      task('110'),
      task('204', { assigneeId: 'colleague', status: 'Assigned' }),
    ];

    const groups = myTaskGroups(tasks, 'me');

    expect(groups.current.map((item) => item.id)).toEqual(['102']);
    expect(groups.assigned.map((item) => item.id)).toEqual(['301']);
    expect(groups.claimable.map((item) => item.id)).toEqual(['208', '110']); // server order kept
  });

  it('the_supervisor_sees_open_active_and_awaiting_inspection_apart', () => {
    const groups = supervisorGroups([
      task('101'),
      task('102', { status: 'Assigned', assigneeId: 'a' }),
      task('103', { status: 'InProgress', assigneeId: 'a' }),
      task('104', { status: 'Completed', awaitingInspection: true }),
      task('105', { status: 'Completed', awaitingInspection: false }),
    ]);

    expect(groups.open.map((item) => item.id)).toEqual(['101']);
    expect(groups.active.map((item) => item.id)).toEqual(['102', '103']);
    expect(groups.inspection.map((item) => item.id)).toEqual(['104']);
  });

  it('eta_is_shown_as_hours_and_minutes', () => {
    expect(hhmm('15:20:00')).toBe('15:20');
    expect(hhmm(null)).toBeNull();
  });
});
