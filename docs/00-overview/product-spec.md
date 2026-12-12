# Product Specification

Status: **Approved (v1)** · Owner: project owner · Last updated: 2026-12-12

## 1. Vision

An event-driven operations platform for independent and boutique hotels, where every department works off the same live state: a guest request, a check-out or a broken air conditioner propagates instantly to the right people, with an auditable trail and safe AI assistance.

## 2. Problem

Small and mid-size hotels run on a legacy PMS plus WhatsApp groups, paper and spreadsheets. Departments do not share live state:
- Housekeeping does not know a guest asked for early check-in.
- The front desk does not know a room just went out of order.
- Guest requests get lost between shifts; nobody owns the delay.
- Managers learn about problems from bad online reviews, days later.

## 3. Target customers and audiences

| Audience | Description |
|---|---|
| Customers (future) | Independent and boutique hotels and small chains, 20–150 rooms; initial geography EU + Türkiye. Country-specific compliance via adapters. |
| Portfolio audience (now) | EU/UK software consultancies and B2B SaaS companies evaluating a .NET + Angular engineer, typically for remote contractor roles. They spend 5–15 minutes on a portfolio: live demo, README, architecture docs, a look at the code. |

## 4. User groups

| Interface | Users | Device |
|---|---|---|
| Guest | Hotel guests (no account) | Own phone via QR |
| Front Desk | Receptionists, front office manager | Desktop |
| F&B | Kitchen staff, service/runners, F&B manager | Kitchen display (tablet/TV), phone |
| Housekeeping | Housekeepers, supervisor | Phone |
| Maintenance | Technicians, supervisor | Phone |
| Management | General manager, owner | Desktop, tablet |
| Platform Admin | SaaS operator | Desktop |

## 5. Core value propositions

1. **One live operational state** shared across departments (real-time, event-driven).
2. **Guest self-service** through QR, in the guest's own language, no app install.
3. **Problems caught before they become reviews**: SLA tracking, escalation, Guest Recovery Engine.
4. **Managers automate their own workflows** without code: Automation Builder with dry-run.
5. **An AI concierge that can act safely**, within the guest's own permissions, with explicit confirmation.

## 6. Signature features (portfolio differentiators)

| Feature | What it demonstrates | Release |
|---|---|---|
| Live Multi-Role Demo | One-click role switching; several role panels side by side reacting in real time | v0.1 |
| Tenant Isolation Playground | Two demo hotels proving they cannot see each other's data | v0.1 |
| Ops Timeline | Live event stream of the hotel ("the hotel's pulse") | v0.1 (basic), v0.4 (full) |
| Hotel Day Simulator | Deterministic scenario engine running real application commands | v0.2 |
| Guest ↔ Staff Translation | Requests written in any language, staff reads Turkish/English | v0.2 |
| Secure AI Concierge | Tool calling with authorization, confirmation, idempotency, limits | v0.3 |
| Guest Recovery Engine | Rule-based risk signals from SLA breaches, repeats, unresolved issues | v0.3 |
| Automation Builder + Dry-run | Trigger–condition–action rules simulated against past events | v0.4 |

## 7. Product principles

- **Real-time by default.** Every state change is an event; every screen that shows shared state updates live.
- **Safe by construction.** Tenant isolation in multiple layers; least privilege; append-only money; no silent destructive automation.
- **Operational UX first.** Large touch targets, minimal typing, mobile-first for floor staff, clear empty/error states.
- **Explainable automation.** Every automated or AI action answers "why did this happen?" (rule, event, correlation).
- **Finished over broad.** A feature is shown only when it is complete, tested and polished.

## 8. Functional scope (1.0)

Reservations and availability · check-in/check-out, walk-in, extension, room move, no-show · minimal → full night audit · digital folio · guest profiles, preferences and history · housekeeping with smart sequencing · maintenance work orders and room operational status · four-dimension room status and live room board · QR guest app · service requests with SLA and escalation · room service, kitchen display, simple stock · notification center and shift handover · AI concierge · translation · Guest Recovery Engine · Automation Builder · KPIs and reports · rule-based price suggestions · tenant onboarding, staff invitations, feature flags · data retention, CSV import/export · compliance and integration adapters (mocked).

Per-release scope: `docs/05-delivery/release-scope.md`.

## 9. Non-goals (1.0)

- Real OTA / channel manager connectivity (adapter interface + mock only).
- Real payment processing (payments are recorded, not processed).
- Real KBS (Turkish guest identity reporting) and e-invoice submission (adapter + mock).
- ML-based revenue management (rule-based suggestions only).
- Recipe costing and full inventory/procurement.
- Native mobile apps (PWAs only).
- General ledger / full accounting.
- Visual drag-and-drop automation editor (form-based builder only).
- Multi-instance horizontal scaling (designed for, not implemented).

## 10. Non-functional requirements

| Area | Target |
|---|---|
| Tenant isolation | Zero cross-tenant reads/writes; enforced in app, DB (RLS), realtime, jobs, cache, files, exports; verified in CI |
| Consistency | Inventory and folio strongly consistent; cross-module side effects eventually consistent (< 2 s p95 in demo) |
| Realtime | Remote changes visible < 1 s p95 on a single instance; clients resync after reconnect |
| Performance | Availability search < 300 ms p95 for 150 rooms over a 365-day horizon |
| Security | OWASP ASVS L1 baseline; rate limiting; audit trail for privileged actions |
| Privacy | GDPR/KVKK-ready: consent, export, erasure/anonymisation, retention |
| Operability | `docker compose up` → full system with seed data in < 5 min on a laptop |
| Demo | Sandbox tenant created < 2 s; demo resets automatically (TTL) |
| i18n | Staff UI EN + TR; guest UI EN, TR, DE, RU, AR (RTL) |
| Accessibility | WCAG 2.1 AA for guest app and key staff screens |
| Browser support | Latest two versions of Chrome, Edge, Firefox, Safari (iOS included) |

## 11. Success criteria

Portfolio:
- A reviewer reaches a working, populated demo in ≤ 2 clicks and ≤ 5 seconds.
- README + landing page explain the architecture in ≤ 5 minutes of reading.
- v0.1 published and used in job applications by ~week 16.

Product:
- A pilot hotel can run front desk + housekeeping + guest requests for a week without spreadsheets (post-1.0 goal).
