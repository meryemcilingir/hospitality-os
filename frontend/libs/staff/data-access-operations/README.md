# staff-data-access-operations

Live operational read models for the staff app: `RoomBoardStore` (Live Room Board, task 2.5), `TimelineStore` (Ops
Timeline with `afterSequence` catch-up, task 2.6), `BusinessDayStore` (business date and property time zone for the
header), `RoomDetailsService` (stay and folio of the selected room) and the pure board/timeline/money helpers. Stores are
provided by the shell layout; each loads only with its permission, follows its realtime message and resyncs after a
reconnect.
