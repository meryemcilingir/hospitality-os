import { execFileSync } from 'node:child_process';
import { join } from 'node:path';
import { workspaceRoot } from '@nx/devkit';

/**
 * Brings the Docker Compose stack's demo data up to today before the suite, like scripts/seed-dev.sh: the API is stopped,
 * the one-shot "seed" service (the API image in its seed-demo mode) loads scripts/seed/dev-seed.sql and plays the template
 * hotel through the real endpoints, then the API and the staff app start again. On a fresh database this creates 30 days
 * of history; later the same day it does nothing. `docker compose up` already seeds, so CI sets HOS_E2E_SEED=0.
 */
export default function globalSetup(): void {
  if (process.env['HOS_E2E_SEED'] === '0') {
    return;
  }

  const repositoryRoot = join(workspaceRoot, '..');
  const compose = (...args: string[]) =>
    execFileSync('docker', ['compose', ...args], { cwd: repositoryRoot, stdio: ['ignore', 'inherit', 'inherit'] });
  compose('stop', 'api');
  compose('run', '--rm', '--no-deps', 'seed');
  compose('up', '-d', '--wait', 'api', 'staff');
}
