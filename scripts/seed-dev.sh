#!/usr/bin/env bash
# Loads scripts/seed/dev-seed.sql into the running Docker Compose database (local development and E2E only).
# Needs the stack up (`docker compose up -d --wait`): the API creates the tables at startup.
# Connects inside the container over the local socket as hos_app (the application role, RLS applies).
set -euo pipefail
cd "$(dirname "$0")/.."
docker compose exec -T postgres sh -c 'psql --no-psqlrc --quiet -v ON_ERROR_STOP=1 -U hos_app -d "$POSTGRES_DB"' \
  < scripts/seed/dev-seed.sql
echo "Seeded: reception@aurora.test / owner@aurora.test (password: Aurora-Demo-2026!)"
