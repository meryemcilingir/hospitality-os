# Development seed (local development and E2E only): runs the compose service "seed" — the API image in its seed-demo
# process mode — which loads scripts/seed/dev-seed.sql (structure, rates, staff) and plays the template hotel's demo
# data through the real endpoints on a virtual clock (30 days of history, or the days missed since the last run).
# `docker compose up` does the same on its own; use this script to bring an already running stack up to today.
# The API is stopped meanwhile: only the seed process may handle the events of the simulated days.
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
docker compose stop api
if ($LASTEXITCODE -ne 0) { throw "Stopping the API failed (exit code $LASTEXITCODE)" }
docker compose run --rm --no-deps seed
if ($LASTEXITCODE -ne 0) { throw "Seeding failed (exit code $LASTEXITCODE)" }
docker compose up -d --wait api staff
if ($LASTEXITCODE -ne 0) { throw "Starting the API failed (exit code $LASTEXITCODE)" }
Write-Output 'Seeded: reception@aurora.test / owner@aurora.test and the staff users (password: Aurora-Demo-2026!)'
