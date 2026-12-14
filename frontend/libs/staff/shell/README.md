# staff-shell

Shell of the staff app (frontend-architecture.md §2): routes (`staffShellRoutes`), login, property picker and the layout
(header with property, business date, property time and live status, theme and account menu; sidebar navigation by
permission and property; owns the realtime connection and provides the operations stores). Pages are lazy children of
the layout (`@hos/staff/feature-operations`: Command Center, Room Board, Ops Timeline).
