# Loads scripts/seed/dev-seed.sql into the running Docker Compose database (local development and E2E only).
# Needs the stack up (`docker compose up -d --wait`): the API creates the tables at startup.
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
Get-Content -Raw scripts/seed/dev-seed.sql |
  docker compose exec -T postgres sh -c 'psql --no-psqlrc --quiet -v ON_ERROR_STOP=1 -U hos_app -d "$POSTGRES_DB"'
if ($LASTEXITCODE -ne 0) { throw "Seeding failed (exit code $LASTEXITCODE)" }
Write-Output 'Seeded: reception@aurora.test / owner@aurora.test (password: Aurora-Demo-2026!)'
