import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { workspaceRoot } from '@nx/devkit';

/**
 * Loads the idempotent dev seed (scripts/seed/dev-seed.sql) into the Docker Compose database before the suite, so the
 * E2E users exist. Set HOS_E2E_SEED=0 to skip (e.g. against a stack seeded another way).
 */
export default function globalSetup(): void {
  if (process.env['HOS_E2E_SEED'] === '0') {
    return;
  }

  const repositoryRoot = join(workspaceRoot, '..');
  const sql = readFileSync(join(repositoryRoot, 'scripts', 'seed', 'dev-seed.sql'), 'utf8');
  execFileSync(
    'docker',
    [
      'compose',
      'exec',
      '-T',
      'postgres',
      'sh',
      '-c',
      'psql --no-psqlrc --quiet -v ON_ERROR_STOP=1 -U hos_app -d "$POSTGRES_DB"',
    ],
    { cwd: repositoryRoot, input: sql, stdio: ['pipe', 'inherit', 'inherit'] },
  );
}
