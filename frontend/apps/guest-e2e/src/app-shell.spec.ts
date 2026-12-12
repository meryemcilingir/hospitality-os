import { expect, test } from '@playwright/test';

test('app shell boots', async ({ page }) => {
  await page.goto('/');

  await expect(page.locator('hos-root')).toBeAttached();
});
