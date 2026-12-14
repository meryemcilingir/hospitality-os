import { expect, test } from '@playwright/test';

/**
 * Task 0.12a / Phase 0 exit: login → property selection → empty dashboard → logout against the real stack
 * (API, PostgreSQL with RLS, SignalR through the same-origin proxy). Users come from scripts/seed/dev-seed.sql.
 */
const receptionist = { email: 'reception@aurora.test', password: 'Aurora-Demo-2026!' };

test('receptionist signs in, picks a property, sees the empty dashboard and signs out', async ({ page }) => {
  await page.goto('/');
  await expect(page).toHaveURL(/\/login/);

  await page.getByLabel('Email').fill(receptionist.email);
  await page.getByLabel('Password').fill(receptionist.password);
  await page.getByRole('button', { name: 'Sign in' }).click();

  // Two property-level assignments → the picker lists both properties of the tenant, with names.
  await expect(page).toHaveURL(/\/select-property$/);
  await expect(page.getByRole('heading', { name: 'Aurora Hotels' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Aurora Boutique Hotel' })).toBeVisible();
  await page.getByRole('button', { name: 'Aurora Bodrum' }).click();

  await expect(page).toHaveURL(/\/$/);
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible();
  await expect(page.getByText('Nothing here yet')).toBeVisible();
  await expect(page.getByTestId('current-context')).toHaveText('Aurora Bodrum');
  await expect(page.getByTestId('current-user')).toHaveText('Ada Reception');
  // Permissions came from GET /api/me/permissions for the selected property.
  await expect(page.getByTestId('permission-count')).not.toHaveText(/^0 /);
  // The SignalR connection through the proxy is up.
  await expect(page.getByRole('status')).toHaveText('Live');

  // A reload keeps the session: the access token was only in memory, the refresh cookie restores it.
  await page.reload();
  await expect(page.getByTestId('current-context')).toHaveText('Aurora Bodrum');

  // Sign-out lives in the account menu of the header.
  await page.getByRole('button', { name: 'Account menu' }).click();
  await page.getByRole('menuitem', { name: 'Sign out' }).click();
  await expect(page).toHaveURL(/\/login/);

  // The refresh cookie is gone: a protected URL leads back to the login page.
  await page.goto('/');
  await expect(page).toHaveURL(/\/login/);
});

test('wrong password shows the error and stays on the login page', async ({ page }) => {
  await page.goto('/login');
  await page.getByLabel('Email').fill(receptionist.email);
  await page.getByLabel('Password').fill('not-the-password');
  await page.getByRole('button', { name: 'Sign in' }).click();

  await expect(page.getByRole('alert')).toHaveText('Email or password is incorrect.');
  await expect(page).toHaveURL(/\/login/);
});

test('language switches to Turkish at runtime', async ({ page }) => {
  await page.goto('/login');
  await page.getByRole('button', { name: 'Türkçe' }).click();

  await expect(page.getByRole('button', { name: 'Giriş yap' })).toBeVisible();
  await expect(page.locator('html')).toHaveAttribute('lang', 'tr');
});

test('theme switches to dark at runtime and is remembered after a reload', async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'light' });
  await page.goto('/login');
  const html = page.locator('html');
  await expect(html).toHaveAttribute('data-theme', 'light');
  const lightBackground = await page.evaluate(() => getComputedStyle(document.documentElement).backgroundColor);

  await page.getByRole('button', { name: 'Switch to dark theme' }).click();

  await expect(html).toHaveAttribute('data-theme', 'dark');
  // The design tokens switched: the page background is the dark --color-bg (#0F1114).
  await expect
    .poll(() => page.evaluate(() => getComputedStyle(document.documentElement).backgroundColor))
    .toBe('rgb(15, 17, 20)');
  expect(lightBackground).not.toBe('rgb(15, 17, 20)');

  await page.reload();
  await expect(html).toHaveAttribute('data-theme', 'dark');
  await expect(page.getByRole('button', { name: 'Switch to light theme' })).toBeVisible();
});
