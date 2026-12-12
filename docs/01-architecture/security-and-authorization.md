# Security and Authorization

## 1. Authentication

| Principal | Mechanism | Lifetime |
|---|---|---|
| Staff | ASP.NET Core Identity (password hashing, lockout) → JWT access token + rotating refresh token (stored hashed, httpOnly cookie for refresh) | Access 15 min, refresh 7 days, rotation with reuse detection |
| Guest | Guest access token behind the QR code (random 256-bit, stored hashed), bound to one Stay; static in-room QR requires last-name verification (rules G1–G4) | Issued at check-in, revoked at check-out (room move keeps the stay and its tokens) |
| Demo visitor | Real staff JWTs for seeded demo users of the visitor's sandbox tenant (ADR-0007) | Until sandbox expiry |
| Platform admin | Staff auth + `platform` claim; MFA required (v1.0) | As staff |

Claims in the staff JWT: `sub`, `tid`, `pid` (active property), `perm` is **not** embedded (permissions resolved server-side and cached per user+property, invalidated on role change) to keep tokens small and revocation fast.

**Why not Keycloak/external IdP:** free but adds an operational component and a learning curve that do not serve the portfolio story. SSO for customers can be added later behind the same JWT validation.

## 2. Authorization model

- **Permission**: constant string defined in code, grouped per module (`reservations.create`). New permissions only via code.
- **Role**: named set of permissions. System role templates ship with the product; tenants can clone and customise them (v1.0).
- **Role assignment**: `(User, Role, ScopeType = Organization | Property, ScopeId)`.
- **Resource-based rules**: checks on the specific resource on top of permissions — "own" tasks, amount limits, department boundaries. Implemented in feature handlers (they need the loaded resource).
- **No privilege escalation**: a user can only grant roles whose permissions are a subset of their own effective permissions at that scope.
- Every endpoint declares exactly one permission (or `guest.*` capability). A startup check fails if an endpoint has none.

## 3. Roles

| Code | Role | Typical scope |
|---|---|---|
| PA | Platform Admin | Platform |
| OW | Owner / Org Admin | Organization |
| GM | General Manager | Property |
| FDM | Front Office Manager | Property |
| REC | Receptionist | Property |
| HKS | Housekeeping Supervisor | Property |
| HK | Housekeeper | Property |
| MTS | Maintenance Supervisor | Property |
| TEC | Technician | Property |
| FBM | F&B Manager | Property |
| KIT | Kitchen Staff | Property |
| SRV | Service / Runner | Property |

## 4. Permission matrix

● allowed · ◐ own/limited (see notes) · — denied

| Permission (group) | PA | OW | GM | FDM | REC | HKS | HK | MTS | TEC | FBM | KIT | SRV |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| platform.tenants.manage | ● | — | — | — | — | — | — | — | — | — | — | — |
| platform.impersonate (audited) | ● | — | — | — | — | — | — | — | — | — | — | — |
| platform.outbox.manage (failed events, replay) | ● | — | — | — | — | — | — | — | — | — | — | — |
| org.properties.manage | — | ● | — | — | — | — | — | — | — | — | — | — |
| staff.invite / staff.manage | — | ● | ● | ◐¹ | — | ◐¹ | — | ◐¹ | — | ◐¹ | — | — |
| roles.manage | — | ● | ◐² | — | — | — | — | — | — | — | — | — |
| property.setup.manage | — | ● | ● | — | — | — | — | — | — | — | — | — |
| rates.manage | — | ● | ● | ● | — | — | — | — | — | — | — | — |
| reservations.view | — | ● | ● | ● | ● | ◐³ | — | — | — | — | — | — |
| reservations.create / modify / cancel | — | — | ● | ● | ● | — | — | — | — | — | — | — |
| reservations.assign-room | — | — | ● | ● | ● | — | — | — | — | — | — | — |
| inventory.overbook | — | — | ● | ● | — | — | — | — | — | — | — | — |
| stays.check-in / check-out / move / extend | — | — | ● | ● | ● | — | — | — | — | — | — | — |
| night-audit.run | — | — | ● | ● | ◐⁴ | — | — | — | — | — | — | — |
| folio.view | — | ● | ● | ● | ● | — | — | — | — | ◐⁵ | — | — |
| folio.post-charge | — | — | ● | ● | ● | — | — | — | — | ● | — | — |
| folio.reverse | — | — | ● | ● | ◐⁶ | — | — | — | — | — | — | — |
| payments.record | — | — | ● | ● | ● | — | — | — | — | — | — | — |
| guests.view | — | ● | ● | ● | ● | ◐⁷ | ◐⁷ | — | — | ◐⁷ | — | ◐⁷ |
| guests.view-sensitive (ID documents) | — | — | ● | ● | ● | — | — | — | — | — | — | — |
| guests.export / erase | — | ● | ● | — | — | — | — | — | — | — | — | — |
| hk.board.view | — | ● | ● | ● | ● | ● | ◐ | ● | ◐ | — | — | — |
| hk.tasks.assign / inspect | — | — | ● | — | — | ● | — | — | — | — | — | — |
| hk.tasks.execute | — | — | — | — | — | ● | ◐ | — | — | — | — | — |
| workorders.create | — | — | ● | ● | ● | ● | ● | ● | ● | ● | ● | ● |
| workorders.assign / rooms.set-ooo | — | — | ● | — | — | — | — | ● | — | — | — | — |
| workorders.execute | — | — | — | — | — | — | — | ● | ◐ | — | — | — |
| requests.create | — | — | ● | ● | ● | ● | ● | ● | ● | ● | ● | ● |
| requests.manage / sla.view | — | — | ● | ● | ● | ● | — | ● | — | ● | — | — |
| sla.policies.manage | — | ● | ● | — | — | — | — | — | — | — | — | — |
| recovery.cases.manage | — | — | ● | ● | — | — | — | — | — | — | — | — |
| menu.manage / stock.manage | — | — | ● | — | — | — | — | — | — | ● | — | — |
| orders.view | — | — | ● | ● | ● | — | — | — | — | ● | ● | ● |
| orders.update-status | — | — | — | — | — | — | — | — | — | ● | ● | ◐⁸ |
| concierge.configure / logs.view | — | ● | ● | — | — | — | — | — | — | — | — | — |
| automations.manage / dry-run | — | ● | ● | — | — | — | — | — | — | — | — | — |
| timeline.view | — | ● | ● | ● | ● | ● | — | ● | — | ● | — | — |
| reports.operational | — | ● | ● | ● | — | ● | — | ● | — | ● | — | — |
| reports.financial | — | ● | ● | ◐⁹ | — | — | — | — | — | — | — | — |
| audit.view | ◐¹⁰ | ● | ● | — | — | — | — | — | — | — | — | — |
| handover.write / view | — | — | ● | ● | ● | ● | ● | ● | ● | ● | ● | ● |

**Notes**
1. Department supervisors invite/deactivate only users of their own department and assign only less-privileged roles.
2. GM manages roles within their property, never beyond their own permissions.
3. HKS sees arrivals/departures (name, ETA, VIP flag, room) but no rates or payments.
4. Only if the property grants night audit to the receptionist role.
5. F&B charges only.
6. Up to a property-defined amount; above it FDM/GM approval.
7. Operational view only: name, room, language, department-relevant preferences (allergies for F&B, pillow type for HK). No contact or ID data.
8. Only `Ready → PickedUp → Delivered`.
9. Revenue reports, not owner-level reports.
10. Only during an active, reason-logged impersonation session.

## 5. Guest capabilities (token-based, fixed set)

`guest.stay.view` · `guest.folio.view-summary` · `guest.orders.create` (charge-to-room if eligible) · `guest.requests.create/view` · `guest.privacy.set` (DND/MUR) · `guest.concierge.chat` · `guest.preferences.manage` · `guest.consents.manage`.

Guests are not RBAC users. Keeping the guest surface separate from the staff model means a bug in role configuration can never give a guest staff powers.

## 6. Security controls

| Control | Implementation |
|---|---|
| Input validation | FluentValidation validator per command (Q7); reject unknown fields |
| Output | DTOs only; never serialise entities |
| Rate limiting | ASP.NET Core rate limiter: per user, per guest token, per IP (anonymous/demo) |
| CORS | Explicit origins per environment |
| Headers | HSTS, CSP for Angular apps, `X-Content-Type-Options`, `Referrer-Policy` |
| Secrets | Environment variables / user-secrets in dev; never committed; `.env.example` only. Docker Compose fails to start when a required secret is missing (`${VAR:?}`) |
| Infrastructure probes | `/health/live`, `/health/ready` are the only anonymous non-guest endpoints; they return status only, never exception details |
| Local ports | Docker Compose binds every published port to `127.0.0.1` |
| Password policy | Identity defaults + lockout; breached-password check later |
| Audit | Privileged changes (roles, folio reversals, overbooking, OOO, impersonation, data erasure, automation changes) |
| PII | Encrypted columns for ID documents; masked in logs; redacted before AI calls |
| Dependencies | Dependabot/Renovate + `dotnet list package --vulnerable` in CI |
| QR tokens | Unguessable, hashed at rest, revoked on check-out/room move, rate-limited |
| Demo | Demo endpoints only for `IsDemo` tenants; sandbox creation rate-limited per IP; global sandbox cap |

## 7. Audit log

Separate from domain events (events describe business facts for consumers; the audit log answers "who changed what" for accountability).

Fields: `Id, TenantId, PropertyId, UserId, ImpersonatorId?, Action, EntityType, EntityId, Before (jsonb), After (jsonb), Ip, UserAgent, CorrelationId, OccurredAt`.
Append-only, monthly partitions, retention configurable per tenant. Written by a `SaveChanges` interceptor for entities marked `[Audited]` plus explicit audit calls for non-entity actions (login, impersonation, export).
