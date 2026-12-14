import { APIRequestContext, Browser, expect, Page, test } from '@playwright/test';
import { addDays, apiSession, businessDate, idempotencyHeaders, signIn, uniqueName, users } from './support/staff';

/** Suites (STE ×2) are the smallest room type of the template hotel: few bookings bring it to its last room. */
const TYPE = 'STE';

interface Availability {
  roomTypes: {
    roomTypeId: string;
    code: string;
    available: number;
    ratePlans: { ratePlanId: string; code: string }[];
  }[];
}

/**
 * F-4 Concurrent last room (apps-pages-and-flows.md §4): two receptionists book the last suite for the same nights at
 * the same moment — exactly one booking goes through; the other sees "No availability — just sold" with the
 * alternatives that are still free for those dates (R1). Test bookings are cancelled again afterwards.
 */
test('F-4 two receptionists book the last room at the same time, exactly one succeeds', async ({
  browser,
  baseURL,
}) => {
  const api = await apiSession(baseURL ?? '');
  const created: string[] = [];
  try {
    // Leave exactly one suite for two nights some weeks ahead (outside the demo data's busiest days).
    const arrival = addDays(await businessDate(api), 24);
    const departure = addDays(arrival, 2);
    await bookUntilOneLeft(api, arrival, departure, created);

    const [first, second] = await Promise.all([
      wizardAt(browser, arrival, departure),
      wizardAt(browser, arrival, departure),
    ]);
    await Promise.all([
      first.getByRole('button', { name: 'Book' }).click(),
      second.getByRole('button', { name: 'Book' }).click(),
    ]);

    // One lands on its new reservation, the other is told the room was just sold and sees the alternatives.
    const { winner, loser } = await outcome(first, second);
    await expect(winner.getByTestId('reservation-status')).toHaveText('Confirmed');
    await expect(loser.getByTestId('just-sold')).toContainText('No availability — the last room was just sold');
    await expect(loser.locator(`fieldset[data-room-type="${TYPE}"]`)).toContainText('Sold out');
    await expect(loser.locator('fieldset[data-room-type]').filter({ hasText: 'left' }).first()).toBeVisible();
    created.push(winner.url().split('/').pop() as string);
    await Promise.all([first.context().close(), second.context().close()]);
  } finally {
    for (const id of created) {
      await api.post(`/api/reservations/${id}/cancellation`, { headers: idempotencyHeaders() });
    }
    await api.dispose();
  }
});

/** Which workstation got the room: waits until one of them shows "just sold". */
async function outcome(first: Page, second: Page): Promise<{ winner: Page; loser: Page }> {
  const soldOn = async () =>
    (await first.getByTestId('just-sold').isVisible())
      ? 'first'
      : (await second.getByTestId('just-sold').isVisible())
        ? 'second'
        : null;
  await expect.poll(soldOn, { timeout: 10_000 }).not.toBeNull();
  return (await soldOn()) === 'first' ? { winner: second, loser: first } : { winner: first, loser: second };
}

/** Books suites through the API until one is left for the nights (the setup of "the last room"). */
async function bookUntilOneLeft(
  api: APIRequestContext,
  arrival: string,
  departure: string,
  created: string[],
): Promise<void> {
  for (let attempt = 0; attempt < 3; attempt++) {
    const search = await api.get(`/api/availability?arrival=${arrival}&departure=${departure}&adults=1`);
    const suite = ((await search.json()) as Availability).roomTypes.find((type) => type.code === TYPE);
    if (!suite || suite.available <= 1) {
      expect(suite?.available, `exactly one ${TYPE} left for ${arrival}`).toBe(1);
      return;
    }
    const plan = suite.ratePlans.find((offer) => offer.code === 'BAR') ?? suite.ratePlans[0];
    const response = await api.post('/api/reservations', {
      headers: idempotencyHeaders(),
      data: {
        arrival,
        departure,
        source: 'Phone',
        booker: {
          firstName: 'Setup',
          lastName: uniqueName('F4'),
          email: null,
          phone: null,
          language: 'en',
          vipLevel: 0,
        },
        notes: null,
        lines: [{ roomTypeId: suite.roomTypeId, ratePlanId: plan?.ratePlanId, adults: 1, children: 0 }],
      },
    });
    expect(response.status(), await response.text()).toBe(201);
    created.push(((await response.json()) as { id: string }).id);
  }
}

/** A second workstation: its own browser context, signed in, the wizard filled up to "Book" for one suite. */
async function wizardAt(browser: Browser, arrival: string, departure: string): Promise<Page> {
  const page = await (await browser.newContext({ locale: 'en-US' })).newPage();
  await signIn(page, users.receptionist);
  await page.goto('/reservations/new');
  await page.getByLabel('Arrival', { exact: true }).fill(arrival);
  await page.getByLabel('Departure', { exact: true }).fill(departure);
  await page.getByLabel('Adults', { exact: true }).fill('1');
  await page.getByRole('button', { name: 'Search availability' }).click();
  await page.locator(`fieldset[data-room-type="${TYPE}"]`).getByRole('button', { name: /^BAR/ }).click();
  await page.getByLabel('First name').fill('Last');
  await page.getByLabel('Last name').fill(uniqueName('Room'));
  await page.getByRole('button', { name: 'Continue' }).click();
  await expect(page.getByTestId('wizard-total')).toBeVisible();
  return page;
}
