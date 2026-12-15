# 0018. Demo sandboxes: frozen templates, a catalog-driven clone under RLS, prefix id remapping

- Status: Accepted
- Date: 2026-12-15

## Context
ADR-0006 decided that every visitor gets a temporary tenant cloned from a template hotel with set-based SQL, in under
2 s, with dates shifted to today. Task 2.9 had to decide how, given that:
- the template hotel of the dev environment is created through the real API and **rolls forward** every day (the
  missing days are played), so the exact picture of the design brief (design-tokens.md §6) exists only on the seed day;
- every tenant table is under **forced RLS** (T2) and module code may not touch other modules' tables;
- ids and dates also live **inside text and JSON** (timeline payloads, notification parameters and links, folio
  `source_id` = `<stay id>:<date>`);
- ~13,000 rows across ~40 tables have to be copied in under 2 s, schema growth included.

## Decision
1. **Frozen templates (owner, 2026-12-15).** Right after a *fresh* seed, the seed process copies each demo hotel once
   into a template tenant (`platform.demo_templates`: key, template tenant, template day, time zone) that nothing ever
   changes. Sandboxes clone the template with a shift of *today − template day*, so every sandbox shows the seed day's
   exact picture on today's dates. A database seeded before task 2.9 needs `docker compose down -v` once.
2. **Second hotel (owner).** "Harbor City Hotel" is its own small tenant in `dev-seed.sql` (24 rooms, London, GBP, its
   own staff and accent colour) with a week of history played through the API; it is frozen the same way and cloned
   as every sandbox's sibling tenant for the isolation playground.
3. **Catalog-driven clone under RLS, as `hos_app`.** The cloner reads the tables from the PostgreSQL catalog (every
   table with `tenant_id`, plus `platform.tenants` and the template's users in `identity.users`; history and
   infrastructure tables — outbox, inbox, idempotency, audit, sessions — are left out) and orders them by foreign key.
   It stages the source rows (row-type text) in `platform.tenant_clone_rows` inside the **source** tenant's RLS
   context, switches `app.tenant_id` to the **target** and inserts every table from the staging rows. RLS reads only
   the source; its WITH CHECK makes it impossible to write into any tenant but the target. The staging rows are
   deleted before commit. No BYPASSRLS, no per-module clone code, a new table is cloned without a list to update.
   **Templates are staged once** when they are frozen (`platform.demo_template_rows`, with the catalog's signature):
   a sandbox reads those rows directly and skips the source phase. When a migration changes the catalog, the clone
   falls back to staging the template itself and the demo start-up stages it again.
4. **Prefix id remapping.** Every uuid — keys, references and ids inside text and JSON — gets the clone's random
   8-hex prefix in place of its first 8 hex digits. No mapping table: the same id maps the same way everywhere,
   inside text it is one `regexp_replace`, ids stay unique in the clone (96 bits unchanged) and differ between clones.
   Dates and instants move by the shift; ISO dates inside text move with `platform.clone_dates`. Global unique columns
   are rewritten (user e-mails get a `+demo<prefix>` tag and lose their password; room QR codes are re-hashed).
5. **Deletion through a guarded definer function.** `platform.delete_demo_tenant(tenant)` (SECURITY DEFINER, owner
   `hos_migrator`, still under forced RLS in the tenant's own context) deletes every table with `tenant_id` in
   foreign-key order — append-only folio entries and audit rows included — plus the tenant's users and sessions. It
   refuses every tenant that is not a demo tenant or is a template (rule T6) and is a no-op for a tenant that is gone.
6. **Registry on the platform role.** `platform.demo_sandboxes` (id, both tenant ids, SHA-256 of the visitor's demo
   token, expiry) and `platform.demo_templates` are tenant-less: no rights for `hos_app`, read and written by
   `hos_platform`, which the Platform module may use (architecture test). Registry row first, then both clones in
   parallel (one transaction each); a failure deletes whatever was committed. 3 h TTL, clean-up every 5 min, at most
   50 active sandboxes (the oldest goes), 3 new sandboxes per IP per hour (rate limiter).

## Consequences
- + Measured for both hotels (~18,000 rows): **0.8–1.0 s** in the compose stack on a laptop with staged template rows
  (1.3–2.2 s when every clone staged the template itself); `DemoTemplateSeedTests` asserts < 2 s and the exact picture
  in a sandbox made on the seed day and in one made a day later.
- + Isolation is proven by the clone itself: it runs as the application role and RLS checks every row it writes.
- − Ids of a clone are not time-ordered uuid v7 any more (the time prefix is replaced). Nothing orders by id alone
  (only tie-breakers); new rows written in the sandbox get normal v7 ids.
- − The remapping replaces every uuid inside text, also ids of things that are not cloned (event ids). Harmless today;
  a column that must keep a foreign id inside text would need a rewrite rule.
- − The template is frozen in the dev environment only; the hosted demo (task 2.15) needs its own seed step.

## Alternatives considered
- **Clone the rolling dev tenant**: the picture drifts day by day; rejected by the owner.
- **Per-module clone code through contracts**: ~10 implementations to keep in sync with every schema change.
- **Clone as `hos_platform` (BYPASSRLS)**: needs DML rights on every business table for a BYPASSRLS role and loses the
  WITH CHECK guarantee.
- **Mapping table of old → new ids** (first version): ids inside text needed a lookup per token; the clone took
  2.1 s. JSON staging instead of row-type text was another ~3× slower on the large tables. Staging the template on
  every clone: correct but up to 2.2 s under load; kept only as the fallback.
- **Temporary tables for staging**: `hos_app` has no TEMP privilege (ADR-0012) and should not get it.
