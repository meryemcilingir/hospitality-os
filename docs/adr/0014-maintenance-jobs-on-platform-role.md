# 0014. Scheduled maintenance runs as the platform role, partitions through a definer function

- Status: Accepted
- Date: 2026-12-12

## Context
Task 0.11b adds scheduled maintenance (Q9: `BackgroundService` + `PeriodicTimer`): create audit partitions ahead of
time, delete expired idempotency records (rule E5: 24 h) and delete outbox rows processed more than 7 days ago. The work
is cross-tenant, so `hos_app` (subject to RLS) cannot do it. ADR-0012 offers two other roles:

- `hos_migrator` owns the schemas and could run the DDL, but it is meant for the migration step only; giving the API
  process its credential would let any bug or injection in the API alter or drop the schema.
- `hos_platform` (BYPASSRLS, task 0.8) is the role for cross-tenant platform work, but has no DDL rights — creating a
  partition needs ownership of the parent table.

## Decision
- The maintenance service runs as **`hos_platform`**. The migrator credential stays out of the API, as in ADR-0012.
- DDL only through the migration-owned function `audit.create_monthly_partition(date)`, made `SECURITY DEFINER` with
  `search_path = pg_catalog, pg_temp`; `hos_platform` gets `USAGE` on schema `audit` and `EXECUTE` on that function —
  no `CREATE` and no table rights in `audit`. The function can only create and secure (forced RLS, no
  `UPDATE`/`DELETE` for `hos_app`) one monthly partition of `audit.audit_logs`; the partition is owned by `hos_migrator`.
- Deletions get exactly the rights they need: `SELECT, DELETE` on `idempotency.idempotency_records` (migration
  `IdempotencyMaintenance`) and `DELETE` on every outbox table (`MessagingSql.CreateOutbox`).
- The service ensures the current month and at least the next 3 months (`Maintenance:AuditMonthsAhead`), runs at start
  and every hour; every step is idempotent and independent. A month that already has rows in the default partition
  cannot get its partition (PostgreSQL refuses); this is logged and reported, its rows stay in the default partition.

## Consequences
- + No credential with DDL rights in the running API; `hos_platform` cannot create, alter or drop anything except
  through one narrow, reviewed function.
- + The same role does all cross-tenant platform work; its rights remain listable in a test.
- − `SECURITY DEFINER` code needs care (fixed `search_path`, fully qualified names, `EXECUTE` revoked from `PUBLIC`).
- − If maintenance stops for more than three months, new rows go to the default partition and that month can no longer
  be partitioned without moving rows (an operational runbook, v1.0).

## Alternatives considered
- **Run maintenance as `hos_migrator`**: works, but puts the schema owner's credential into the API process.
- **A separate maintenance process / CronJob with the migrator credential**: more deployment pieces for three small
  jobs; reconsider with a production deployment (roadmap 2.15).
- **Create partitions only in migrations**: needs a release every month; forgotten releases silently fill the default.
- **`pg_partman` / `pg_cron` extensions**: extra extensions on the database image for a problem solved in ~150 lines.

## Note (2026-12-13, task 1.3, owner decision)
Scheduled **per-property** commands follow the same split: `hos_platform` only *lists* `(tenant_id, property_id)` pairs —
through a **column-level** grant on exactly those two columns of the module table (today
`reservations.room_type_inventory`, `SELECT (tenant_id, property_id)`) — and every command then runs as `hos_app` in that
tenant's context (rule T4), like an event consumer. The platform role gains no write right and no access to business
figures; a test lists its column privileges. Mechanism: `AddPropertyJobs()` / `AddPropertyJob<TCommand>()`
(BuildingBlocks.Infrastructure, `Scheduling` settings).
