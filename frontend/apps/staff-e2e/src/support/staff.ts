import { APIRequestContext, expect, Page, request as playwrightRequest } from '@playwright/test';
import { randomUUID } from 'node:crypto';

/** Users of the dev seed (scripts/seed/dev-seed.sql); password for all: local only. */
const PASSWORD = 'Aurora-Demo-2026!';
export const users = {
  receptionist: { email: 'reception@aurora.test', password: PASSWORD },
  frontOffice: { email: 'frontoffice@aurora.test', password: PASSWORD },
  owner: { email: 'owner@aurora.test', password: PASSWORD },
} as const;
export type User = (typeof users)[keyof typeof users];

/** Signs in through the login page and waits for the Command Center. */
export async function signIn(page: Page, user: User): Promise<void> {
  await page.goto('/login');
  await page.getByLabel('Email').fill(user.email);
  await page.getByLabel('Password').fill(user.password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/$/);
}

/** Another workstation: an API session of its own (own refresh cookie, own access token). */
export async function apiSession(baseURL: string, user: User = users.receptionist): Promise<APIRequestContext> {
  const anonymous = await playwrightRequest.newContext({ baseURL });
  const login = await anonymous.post('/api/sessions', { data: user });
  expect(login.ok()).toBeTruthy();
  const { accessToken } = (await login.json()) as { accessToken: string };
  await anonymous.dispose();
  return playwrightRequest.newContext({ baseURL, extraHTTPHeaders: { Authorization: `Bearer ${accessToken}` } });
}

export async function businessDate(api: APIRequestContext): Promise<string> {
  const response = await api.get('/api/business-day');
  expect(response.ok()).toBeTruthy();
  return ((await response.json()) as { date: string }).date;
}

/** The property's calendar date (Europe/Istanbul) right now. */
export function calendarDate(timeZone = 'Europe/Istanbul'): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone, year: 'numeric', month: '2-digit', day: '2-digit' }).format(
    new Date(),
  );
}

export function addDays(isoDate: string, days: number): string {
  const date = new Date(`${isoDate}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
}

export function idempotencyHeaders(): Record<string, string> {
  return { 'Idempotency-Key': randomUUID() };
}

/** A unique last name, so a test finds exactly its own guest in shared demo data. */
export function uniqueName(prefix: string): string {
  return `${prefix}${randomUUID().slice(0, 6).toUpperCase()}`;
}
