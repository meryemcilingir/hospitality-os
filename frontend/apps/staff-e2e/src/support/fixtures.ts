import { test as base } from '@playwright/test';
import { createSandbox, deleteSandbox, Sandbox } from './sandbox';
import { createOwnRooms, OwnRooms, releaseOwnRooms } from './staff';

/**
 * The suite's `test` with the fixture `ownRooms(count)`: rooms only the calling test uses (createOwnRooms), released
 * again when the test ends, passed or failed. Tests that need free rooms take them from here, never from the shared
 * template hotel, so the order the suite runs in does not matter (see e2e-shuffled.yml). And `sandbox`: a hotel of the
 * test's own (a demo sandbox, a fresh copy of the template hotel on today's date) for a test that changes the whole
 * hotel, such as the night audit; deleted when the test ends.
 */
export const test = base.extend<{ ownRooms: (count: number) => Promise<OwnRooms>; sandbox: Sandbox }>({
  sandbox: async ({ baseURL }, use) => {
    const sandbox = await createSandbox(baseURL ?? '');
    await use(sandbox);
    await deleteSandbox(baseURL ?? '', sandbox);
  },
  ownRooms: async ({ baseURL }, use) => {
    const created: OwnRooms[] = [];
    await use(async (count) => {
      const own = await createOwnRooms(baseURL ?? '', count);
      created.push(own);
      return own;
    });
    for (const own of created) {
      await releaseOwnRooms(baseURL ?? '', own);
    }
  },
});

export { expect } from '@playwright/test';
