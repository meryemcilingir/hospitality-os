import { NavSection, visibleNavigation } from './navigation';

describe('visibleNavigation', () => {
  const sections: NavSection[] = [
    {
      label: 'operations',
      items: [
        { path: '/', label: 'dashboard', icon: 'space_dashboard', exact: true },
        { path: '/board', label: 'board', icon: 'meeting_room', permission: 'hk.board.view', requiresProperty: true },
      ],
    },
    { label: 'settings', items: [{ path: '/staff', label: 'staff', icon: 'badge', permission: 'staff.manage' }] },
  ];

  it('items_need_their_permission_and_empty_sections_are_hidden', () => {
    const visible = visibleNavigation(new Set(['hk.board.view']), true, sections);

    expect(visible.map((section) => section.label)).toEqual(['operations']);
    expect(visible[0]?.items.map((item) => item.label)).toEqual(['dashboard', 'board']);
  });

  it('items_without_a_permission_are_always_visible', () => {
    const visible = visibleNavigation(new Set(), true, sections);

    expect(visible.flatMap((section) => section.items.map((item) => item.label))).toEqual(['dashboard']);
  });

  it('property_pages_are_hidden_at_organisation_level', () => {
    const visible = visibleNavigation(new Set(['hk.board.view']), false, sections);

    expect(visible.flatMap((section) => section.items.map((item) => item.label))).toEqual(['dashboard']);
  });

  it('a_page_shared_by_staff_and_supervisors_shows_with_any_of_its_permissions', () => {
    const shared: NavSection[] = [
      {
        label: 'maintenance',
        items: [
          { path: '/wo', label: 'workOrders', icon: 'handyman', anyOf: ['workorders.execute', 'workorders.assign'] },
        ],
      },
    ];

    expect(visibleNavigation(new Set(['workorders.execute']), true, shared)).toHaveLength(1);
    expect(visibleNavigation(new Set(['workorders.assign']), true, shared)).toHaveLength(1);
    expect(visibleNavigation(new Set(['hk.board.view']), true, shared)).toHaveLength(0);
  });
});
