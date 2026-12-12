# Glossary

Hotel-industry and project terms used across code and docs. Code uses these names.

## Hotel operations

| Term | Meaning |
|---|---|
| **ADR** (Average Daily Rate) | Room revenue ÷ rooms sold. (Not to be confused with Architecture Decision Record; in code use `AverageDailyRate`.) |
| **RevPAR** | Revenue per available room = room revenue ÷ rooms available (= Occupancy × ADR). |
| **Occupancy** | Rooms sold ÷ rooms available for a date. |
| **Pickup** | Reservations (rooms/revenue) added for a future date within a period. |
| **BAR** | Best Available Rate; the base public rate other rates derive from. |
| **Rate plan** | A sellable price/condition package (e.g., BAR, Non-refundable, Bed & Breakfast). |
| **Meal plan** | RO (room only), BB (bed & breakfast), HB (half board), FB (full board), AI (all inclusive). |
| **Room type** | Sellable category (e.g., Standard Double). Inventory is counted per room type. |
| **Room assignment** | Linking a reservation line to a physical room for a period. |
| **Business date** | The hotel's accounting day; changes only when night audit completes, not at midnight. |
| **Night audit** | End-of-day process: post room charges, mark no-shows, roll the business date, produce daily figures. |
| **Folio** | The guest's bill: an append-only list of charges and payments for a stay. |
| **Folio routing / split folio** | Sending some charges to another folio (e.g., company pays the room, guest pays extras). Post-1.0. |
| **City ledger** | Accounts receivable for companies/agents billed after check-out. Post-1.0. |
| **Walk-in** | Guest arriving without a reservation. |
| **No-show** | Guest with a reservation who did not arrive by night audit. |
| **Due in / Due out** | Arrivals / departures expected today. |
| **Stayover** | Guest staying another night; room needs a stayover clean. |
| **OOO** (Out of Order) | Room unusable for a period; **removed from sellable inventory**. |
| **OOS** (Out of Service) | Room temporarily unavailable for minor reasons; **still counted in inventory**. |
| **DND** | Do Not Disturb. |
| **MUR** | Make Up Room (guest requests cleaning). |
| **Inspected** | Room checked by a supervisor after cleaning; ready to sell. |
| **Overbooking** | Selling more rooms than physically available, intentionally, within a limit. |
| **KDS** | Kitchen Display System. |
| **Outlet** | A revenue point (restaurant, bar, room service). |
| **OTA** | Online Travel Agency (Booking.com, Expedia…). |
| **Channel manager** | System syncing rates and availability with OTAs. |
| **KBS** | Kimlik Bildirim Sistemi — Turkish mandatory guest identity reporting to police/gendarmerie. |
| **e-Fatura / e-Arşiv** | Turkish electronic invoice systems. |
| **SLA** | Target time to resolve a request category. |
| **Shift handover** | Notes and open items passed from one shift to the next. |

## Project terms

| Term | Meaning |
|---|---|
| **Tenant** | A customer organisation (a hotel company). Owns one or more properties. |
| **Property** | One hotel. Most operational data is property-scoped. |
| **Demo tenant / sandbox** | A temporary tenant cloned from a template for one visitor (`IsDemo = true`, TTL). |
| **Room status dimensions** | Occupancy (FrontDesk), Cleanliness (Housekeeping), Operational (Maintenance), Privacy (GuestServices). |
| **Live Room Board** | Read model composing the four dimensions per room. |
| **Ops Timeline** | Read model of integration events shown as a live feed. |
| **Integration event** | An event published via the outbox for other modules. |
| **Domain event** | An event raised inside a module's aggregate; may be translated into an integration event. |
| **Transactional exception** | One of the explicitly listed cross-module operations allowed to share a DB transaction (ADR-0004). |
| **Orchestrator** | A component that calls other modules' public commands as separate idempotent steps (Night Audit, Concierge, Automation, Simulation). |
| **Guest access token** | Stay-bound token behind the QR code; issued at check-in, revoked at check-out. |
| **Recovery signal / case** | Input and output of the Guest Recovery Engine. |
| **Rule IDs** | `T1`, `R1`, `F6`… — identifiers of business rules in `02-domain/business-rules.md`. |
