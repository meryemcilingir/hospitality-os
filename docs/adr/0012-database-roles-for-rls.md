# 0012. Separate database roles for migrations and the application, forced RLS

- Status: Accepted
- Date: 2026-12-12

## Context
ADR-0002 makes PostgreSQL row-level security (RLS) the second, independent isolation layer (rule T2). RLS only protects
anything if the role that runs queries is subject to it:

- **Superusers** and roles with **`BYPASSRLS`** skip every policy.
- A table's **owner** skips the policies of its own table unless the table has `FORCE ROW LEVEL SECURITY`.

From task 0.2 to 0.5 the API connected as the PostgreSQL superuser from `.env` (`POSTGRES_USER`), so RLS would have been
decorative. The tenant setting must also never survive on a pooled connection (multi-tenancy.md §4).

## Decision
Three roles, each with one job:

| Role | Attributes | Owns | Used by |
|---|---|---|---|
| `POSTGRES_USER` (bootstrap superuser) | `SUPERUSER` | the cluster | The postgres container's init script only: creates the roles and the database. The application never connects with it. |
| `hos_migrator` | `NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE`, `CREATE` on the database | every module schema and table | Migrations (at startup in development and tests, `Database:MigrateOnStartup`; a dedicated migration step in other environments). |
| `hos_app` | `NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE` | nothing | Every request, consumer and job (`ConnectionStrings:Database`). |

- `hos_app` gets **DML only** (`SELECT, INSERT, UPDATE, DELETE` on tables, `USAGE` on schemas and sequences) through
  `ALTER DEFAULT PRIVILEGES FOR ROLE hos_migrator`, so every table a migration creates is usable without a hand-written
  `GRANT`, and nothing else is: no `TRUNCATE`, `REFERENCES`, `TRIGGER`, DDL or ownership. Stricter tables (insert-only
  folio entries, task 1.10) revoke in their own migration. `PUBLIC` loses `CONNECT` on the database.
- Every tenant-scoped table gets `ENABLE` **and** `FORCE ROW LEVEL SECURITY` and the policy `tenant_isolation`
  (`USING` and `WITH CHECK`) on `NULLIF(current_setting('app.tenant_id', true), '')::uuid`, via the migration helper
  `EnableTenantRowLevelSecurity`. `FORCE` also binds the owner `hos_migrator`; `NULLIF` makes both "never set" (`NULL`)
  and "transaction-local value already ended" (`''`) fail closed without a cast error.
- The tenant is set per transaction with `set_config('app.tenant_id', @tenant, true)` (`SET LOCAL` with a bind
  parameter) by the unit of work (`DbSession`) and by an EF Core transaction interceptor.
- Roles are created by `deploy/postgres/init/01-roles.sh`, mounted into `/docker-entrypoint-initdb.d` by Docker Compose
  and copied into the Testcontainers PostgreSQL by the integration tests: tests run against the production role setup.
  Passwords come from `.env` (`HOS_MIGRATOR_PASSWORD`, `HOS_APP_PASSWORD`) and travel as psql variables.
- A fourth role `hos_platform` with `BYPASSRLS` for cross-tenant platform work (outbox polling, sandbox cleanup) is
  **not** created now; it arrives with the outbox in task 0.8, used only by Platform infrastructure.

## Consequences
- + RLS is effective: tests prove `hos_app` is no superuser, owns nothing, cannot disable or drop a policy, cannot
  `SET ROLE hos_migrator`, and `row_security = off` makes its queries fail instead of bypassing the policies.
- + A missed `FORCE` or policy is caught by the migration test, which checks every table with a `tenant_id` column.
- + A compromised or buggy application cannot change the schema or truncate tables.
- − Two connection strings to manage; development runs migrations at startup with a second credential.
- − Roles are only created on an empty data directory: existing local databases need `docker compose down -v` once.
- − Default privileges apply only to objects created by `hos_migrator`; a migration run with another role would create
  tables `hos_app` cannot use (fails loudly in tests, never silently grants too much).

## Alternatives considered
- **Application connects as the owner, rely on `FORCE`**: the owner can still `ALTER TABLE … DISABLE ROW LEVEL SECURITY`
  or drop policies, so a SQL injection or bug could switch isolation off.
- **One role, no separation of migrations**: same problem; also lets the application run DDL.
- **Explicit `GRANT` per table in each migration**: easy to forget; default privileges make the safe path the default.
- **Plain `SET` per request / connection reset on return**: Npgsql's reset on close (`DISCARD ALL`) hides a session-level
  `SET` today, but not behind a transaction-pooling proxy or for several units of work on one connection; `SET LOCAL`
  is safe on its own, and a test proves it with the reset switched off.
- **Create roles from EF migrations**: roles are cluster-wide, need superuser rights, and must exist before the first
  migration connects.
