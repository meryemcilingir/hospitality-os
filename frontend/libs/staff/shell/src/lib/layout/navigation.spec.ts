import { NavSection, visibleNavigation } from './navigation';

describe('visibleNavigation', () => {
  const sections: NavSection[] = [
    {
      label: 'operations',
      items: [
        { path: '/', label: 'dashboard', icon: 'space_dashboard', exact: true },
        { path: '/board', label: 'board', icon: 'meeting_room', permission: 'hk.board.view' },
      ],
    },
    { label: 'settings', items: [{ path: '/staff', label: 'staff', icon: 'badge', permission: 'staff.manage' }] },
  ];

  it('items_need_their_permission_and_empty_sections_are_hidden', () => {
    const visible = visibleNavigation(new Set(['hk.board.view']), sections);

    expect(visible.map((section) => section.label)).toEqual(['operations']);
    expect(visible[0]?.items.map((item) => item.label)).toEqual(['dashboard', 'board']);
  });

  it('items_without_a_permission_are_always_visible', () => {
    const visible = visibleNavigation(new Set(), sections);

    expect(visible.flatMap((section) => section.items.map((item) => item.label))).toEqual(['dashboard']);
  });
});
