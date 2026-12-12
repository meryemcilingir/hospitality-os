# 0010. Append-only folio ledger

- Status: Accepted
- Date: 2026-12-12

## Context
The folio is the guest's bill and the basis for invoicing. Editing or deleting entries destroys the audit trail and is not how hotel accounting works.

## Decision
- Folio entries are insert-only (enforced by DB grants: no UPDATE/DELETE for the app role).
- Corrections are reversal entries referencing the original (rule B1).
- Postings are idempotent per source (rule B3); balance is always derivable (rule B2).
- v1 uses the property currency only; every amount stores its currency code; multi-currency (with exchange-rate snapshot) and split folios come in v1.0.

## Consequences
- + Full audit trail by construction; easy reconciliation; safe retries.
- − Users cannot "fix a typo" in place; the UI must make reversal + repost easy.

## Alternatives considered
- **Mutable entries with audit log**: audit becomes the real ledger; error-prone.
- **Full double-entry general ledger**: out of scope (non-goal); can be fed from folio events later.
