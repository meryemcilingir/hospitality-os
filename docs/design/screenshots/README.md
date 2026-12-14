# Screenshots — Live operations (tasks 2.5, 2.6)

Taken on 2026-12-14 from the Docker Compose stack, signed in as `reception@aurora.test` at Aurora Boutique Hotel,
1440 px wide (and 360 px for the mobile view). The data is what the dev seed and the E2E runs produced through the
public API (a few walk-ins and check-outs); no demo data was invented — the demo template arrives with task 2.9.

| File | Screen |
|---|---|
| `command-center-light.png`, `command-center-dark.png` | Command Center with a selected room |
| `command-center-light-360.png` | Command Center at 360 px (drawer navigation, compact live status) |
| `room-board-light.png`, `room-board-dark.png` | Room Board with filters and the room panel open |
| `ops-timeline-light.png`, `ops-timeline-dark.png` | Ops Timeline, grouped by day in the property's time zone |

## Compared with `../05-command-center-light.png`

Same as the mockup: header with brand, property, business date, time zone, local time and live status; sidebar; KPI
strip (occupancy as `occupied / sellable`, arrivals, departures, OOO, OOS); room rack by floor with the legend and the
four dimensions (neutral occupancy, cleanliness stripe + icon + label, separate OOO/OOS and privacy indicators);
Requires attention; selected room panel ("Room 204 — Occupied"); Housekeeping today; Ops Timeline (today).

Different on purpose:

- **Rack width.** Cells keep the 72 px minimum of the tokens, so at 1440 px the rack takes the full width and
  *Requires attention* moves to the lower row; beside the rack it appears from 1680 px on.
- **No search or notification bell** in the header: neither feature exists yet (they come with their own tasks).
- **Selected room panel** shows type, floor, stay dates, charges, payments and balance. Guest name and rate are not
  shown: the board carries no personal data and the stay API returns no guest name; the folio has no nightly rate.
- **Expected arrivals** counts rooms with an *assigned* arrival today (board flag); arrivals without a room are not
  in the board yet.

Seed realism (reported, not changed): the dev seed starts every room vacant and clean, with no reservations, no OOO/OOS
period and no DND/MUR (privacy arrives with GuestServices, v0.2). The KPI strip, *Requires attention* and the
housekeeping counts therefore show little until data is created — through the UI of later tasks or the demo template
of task 2.9.
