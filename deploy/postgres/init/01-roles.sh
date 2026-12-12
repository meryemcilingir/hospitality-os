#!/usr/bin/env bash
# HospitalityOS database roles (ADR-0012). Run once by the postgres image entrypoint on an EMPTY data directory
# (/docker-entrypoint-initdb.d), as the bootstrap superuser. Testcontainers copies this same file into its container.
#
#   hos_migrator  NOSUPERUSER, owns the schemas and tables, runs migrations. Never used by requests.
#   hos_app       NOSUPERUSER NOBYPASSRLS, owns nothing, DML only (granted automatically through default privileges).
#                 Every request and job connects with it, so row-level security always applies (rule T2).
#
# The superuser (POSTGRES_USER) only creates roles and the database; the application never connects with it.
# A role with BYPASSRLS for platform-wide jobs (hos_platform) is added with the outbox (task 0.8), not here.
set -euo pipefail

: "${HOS_MIGRATOR_PASSWORD:?HOS_MIGRATOR_PASSWORD must be set}"
: "${HOS_APP_PASSWORD:?HOS_APP_PASSWORD must be set}"

# Passwords travel as psql variables (:'name' quotes them as SQL literals), never spliced into SQL by the shell.
psql --set=ON_ERROR_STOP=1 --no-psqlrc \
  --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
  --set=db="$POSTGRES_DB" \
  --set=migrator_password="$HOS_MIGRATOR_PASSWORD" \
  --set=app_password="$HOS_APP_PASSWORD" <<'SQL'
CREATE ROLE hos_migrator LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS
  PASSWORD :'migrator_password';
CREATE ROLE hos_app LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS
  PASSWORD :'app_password';

-- Only our roles may connect; the migrator may create the module schemas.
REVOKE ALL ON DATABASE :"db" FROM PUBLIC;
GRANT CONNECT, CREATE ON DATABASE :"db" TO hos_migrator;
GRANT CONNECT ON DATABASE :"db" TO hos_app;

-- Nobody but the superuser creates objects in public (PostgreSQL 15+ already defaults to this).
REVOKE CREATE ON SCHEMA public FROM PUBLIC;

-- Whatever hos_migrator creates from now on is usable by hos_app for DML only: no TRUNCATE, REFERENCES, TRIGGER,
-- no DDL, no ownership. Tables that must be stricter (e.g. insert-only folio entries, task 1.10) revoke in their migration.
ALTER DEFAULT PRIVILEGES FOR ROLE hos_migrator GRANT USAGE ON SCHEMAS TO hos_app;
ALTER DEFAULT PRIVILEGES FOR ROLE hos_migrator GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO hos_app;
ALTER DEFAULT PRIVILEGES FOR ROLE hos_migrator GRANT USAGE, SELECT ON SEQUENCES TO hos_app;
SQL
