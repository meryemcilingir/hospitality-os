#!/usr/bin/env bash
# Development seed (local development and E2E only): runs the compose service "seed" — the API image in its seed-demo
# process mode — which loads scripts/seed/dev-seed.sql (structure, rates, staff) and plays the template hotel's demo
# data through the real endpoints on a virtual clock (30 days of history, or the days missed since the last run).
# `docker compose up` does the same on its own; use this script to bring an already running stack up to today.
# The API is stopped meanwhile: only the seed process may handle the events of the simulated days.
set -euo pipefail
cd "$(dirname "$0")/.."
docker compose stop api
docker compose run --rm --no-deps seed
docker compose up -d --wait api staff
echo "Seeded: reception@aurora.test / owner@aurora.test and the staff users (password: Aurora-Demo-2026!)"
