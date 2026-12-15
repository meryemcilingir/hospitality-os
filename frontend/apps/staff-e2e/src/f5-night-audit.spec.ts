import { APIRequestContext, expect, test } from '@playwright/test';
import { outboxDrain, outboxMark, outboxPending } from './support/outbox';
import { addDays, apiSession, businessDate, calendarDate, signIn, users } from './support/staff';

interface Folio {
  entries: { category: string | null; businessDate: string; type: string }[];
}

/**
 * F-5 Night audit (apps-pages-and-flows.md §4): the front office manager runs the night audit — no-shows marked, room
 * charges posted, figures recorded, business date advanced — and running it again the same night changes nothing.
 * Runs after F-1 and F-4 (file order): from here on the hotel is on tomorrow's business date.
 */
test('F-5 the night audit closes the day, posts room charges once and cannot run twice', async ({ page, baseURL }) => {
  const api = await apiSession(baseURL ?? '', users.frontOffice);
  const audited = await auditableBusinessDate(api);
  const guest = await stayingTonight(api, audited);

  await signIn(page, users.frontOffice);
  await page.getByRole('navigation').getByRole('link', { name: 'Night Audit' }).click();
  await expect(page.getByRole('heading', { name: 'Night Audit', level: 1 })).toBeVisible();
  const mark = outboxMark();
  await page.getByRole('button', { name: 'Run night audit' }).click();

  // Every step completed, the day is closed and the header shows the next business date.
  const steps = page.getByTestId('audit-steps').getByRole('listitem');
  await expect(steps).toHaveCount(5);
  await expect(page.getByTestId('audit-steps').locator('[data-status="Completed"]')).toHaveCount(5);
  await expect(page.getByTestId('audit-completed')).toBeVisible();
  expect(await businessDate(api)).toBe(addDays(audited, 1));

  // Measurement (performance-measurements.md §1): how long the outboxes take to deliver the audit's events.
  await expect.poll(outboxPending, { timeout: 60_000, intervals: [250] }).toBe(0);
  const drain = outboxDrain(mark);
  const slowest = drain.outboxes.map((outbox) => `${outbox.outbox} ${outbox.events}/${outbox.maxWaitMs} ms`).join(', ');
  test.info().annotations.push({
    type: 'outbox drain',
    description: `${drain.events} events drained in ${drain.drainMs} ms (per outbox events/max wait: ${slowest})`,
  });
  console.log(`Night audit: ${drain.events} events drained in ${drain.drainMs} ms (${slowest})`);

  // The in-house guest's folio has exactly one room charge for the audited date (B3).
  // Billing posts it from the audit's event, so it may arrive a moment later.
  const roomCharges = async () => {
    const folio = (await (await api.get(`/api/folios?stayId=${guest}`)).json()) as Folio;
    return folio.entries.filter((entry) => entry.category === 'Room' && entry.businessDate === audited).length;
  };
  await expect.poll(roomCharges, { timeout: 10_000 }).toBe(1);

  // Again the same night: refused, nothing changes.
  await page.getByRole('button', { name: 'Run night audit' }).click();
  await expect(page.getByTestId('audit-message')).toContainText('is not over yet');
  expect(await businessDate(api)).toBe(addDays(audited, 1));
  await api.dispose();
});

/** The business date must not be ahead of the calendar (it is after a night audit already ran today). */
async function auditableBusinessDate(api: APIRequestContext): Promise<string> {
  const date = await businessDate(api);
  if (date > calendarDate()) {
    throw new Error(
      `The business date ${date} was already audited today; F-5 needs a fresh demo hotel (docker compose down -v).`,
    );
  }
  return date;
}

/** An in-house stay with a night on `date` (a guest leaving that day has no room charge for it). */
async function stayingTonight(api: APIRequestContext, date: string): Promise<string> {
  const stays = (await (await api.get('/api/stays')).json()) as { id: string; expectedDeparture: string }[];
  const stay = stays.find((candidate) => candidate.expectedDeparture > date);
  if (!stay) {
    throw new Error('No guest stays tonight in the demo hotel.');
  }
  return stay.id;
}
