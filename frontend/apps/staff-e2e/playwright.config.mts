import { defineConfig, devices } from '@playwright/test';
import { nxE2EPreset } from '@nx/playwright/preset';
import { getReadyUrl, workspaceRoot } from '@nx/devkit';

/**
 * Staff E2E against the real stack. Default target: the Docker Compose staff container (http://localhost:4200,
 * `docker compose up -d --wait`), which proxies /api and /hubs to the API. BASE_URL points elsewhere; with
 * HOS_E2E_DEV_SERVER=1 the Angular dev server (proxy to the API on :8080) is started instead.
 * The global setup loads scripts/seed/dev-seed.sql into the compose database (HOS_E2E_SEED=0 skips it).
 */
const useDevServer = process.env['HOS_E2E_DEV_SERVER'] === '1';
const baseURL =
  process.env['BASE_URL'] || (useDevServer ? getReadyUrl('http://localhost:4200') : 'http://localhost:4200');

export default defineConfig({
  ...nxE2EPreset(import.meta.dirname, { testDir: './src' }),
  globalSetup: './src/global-setup.ts',
  // One stack, shared users: run the flows one after another.
  workers: 1,
  // No retries, also in CI (the Nx preset would add two): a test that fails once is a failure. Tests own their data
  // (support/fixtures.ts), so the order they run in does not matter; e2e-shuffled.yml checks that.
  retries: 0,
  fullyParallel: false,
  use: {
    baseURL,
    locale: 'en-US',
    trace: 'retain-on-failure',
  },
  webServer: useDevServer
    ? {
        command: 'npx nx run staff:serve',
        url: getReadyUrl('http://localhost:4200'),
        reuseExistingServer: true,
        cwd: workspaceRoot,
      }
    : undefined,
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
});
