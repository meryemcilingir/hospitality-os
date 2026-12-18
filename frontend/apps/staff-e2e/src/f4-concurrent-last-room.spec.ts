import { APIRequestContext, Browser, Page } from '@playwright/test';
import { expect, test } from './support/fixtures';
import {
  addDays,
  apiSession,
  BAR_RATE_PLAN,
  businessDate,
  idempotencyHeaders,
  signIn,
  uniqueName,
  users,
} from './support/staff';

interface Availability {
  roomTypes: { code: string; available: number }[];
}

/**
 * F-4 Concurrent last room (apps-pages-and-flows.md §4): two receptionists book the last room of a type for the same nights at
 * the same moment — exactly one booking goes through; the other sees "No availability — just sold" with the
 * alternatives that are still free for those dates (R1). The room type is the test's own (ownRooms, two rooms): one is
 * booked through the API first, so exactly one is left; a second own type is the alternative that is still free. Test bookings are cancelled again afterwards.
 */
test('F-4 two receptionists book the last room at the same time, exactly one succeeds', async ({
  browser,
  baseURL,
  ownRooms,
}) => {
  const { roomTypeId, code } = await ownRooms(2);
  const alternative = await ownRooms(1);
  const api = await apiSession(baseURL ?? '');
  const created: string[] = [];
  try {
    // Leave exactly one room of the type for two nights from tomorrow.
    const arrival = addDays(await businessDate(api), 1);
    const departure = addDays(arrival, 2);
    created.push(await bookOne(api, roomTypeId, arrival, departure));
    expect(await available(api, code, arrival, departure), `exactly one ${code} left for ${arrival}`).toBe(1);

    const [first, second] = await Promise.all([
      wizardAt(browser, code, arrival, departure),
      wizardAt(browser, code, arrival, departure),
    ]);
    await Promise.all([
      first.getByRole('button', { name: 'Book' }).click(),
      second.getByRole('button', { name: 'Book' }).click(),
    ]);

    // One lands on its new reservation, the other is told the room was just sold and sees the alternatives.
    const { winner, loser } = await outcome(first, second);
    await expect(winner.getByTestId('reservation-status')).toHaveText('Confirmed');
    await expect(loser.getByTestId('just-sold')).toContainText('No availability — the last room was just sold');
    await expect(loser.locator(`fieldset[data-room-type="${code}"]`)).toContainText('Sold out');
    await expect(loser.locator(`fieldset[data-room-type="${alternative.code}"]`)).toContainText('left');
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

/** How many rooms of the type the availability search offers for the nights. */
async function available(api: APIRequestContext, code: string, arrival: string, departure: string): Promise<number> {
  const search = await api.get(`/api/availability?arrival=${arrival}&departure=${departure}&adults=1`);
  return ((await search.json()) as Availability).roomTypes.find((type) => type.code === code)?.available ?? 0;
}

/** Books one room of the type through the API (the setup of "the last room"); returns the reservation id. */
async function bookOne(
  api: APIRequestContext,
  roomTypeId: string,
  arrival: string,
  departure: string,
): Promise<string> {
  const response = await api.post('/api/reservations', {
    headers: idempotencyHeaders(),
    data: {
      arrival,
      departure,
      source: 'Phone',
      booker: { firstName: 'Setup', lastName: uniqueName('F4'), email: null, phone: null, language: 'en', vipLevel: 0 },
      notes: null,
      lines: [{ roomTypeId, ratePlanId: BAR_RATE_PLAN, adults: 1, children: 0 }],
    },
  });
  expect(response.status(), await response.text()).toBe(201);
  return ((await response.json()) as { id: string }).id;
}

/** A second workstation: its own browser context, signed in, the wizard filled up to "Book" for one room of the type. */
async function wizardAt(browser: Browser, code: string, arrival: string, departure: string): Promise<Page> {
  const page = await (await browser.newContext({ locale: 'en-US' })).newPage();
  await signIn(page, users.receptionist);
  await page.goto('/reservations/new');
  await page.getByLabel('Arrival', { exact: true }).fill(arrival);
  await page.getByLabel('Departure', { exact: true }).fill(departure);
  await page.getByLabel('Adults', { exact: true }).fill('1');
  await page.getByRole('button', { name: 'Search availability' }).click();
  await page.locator(`fieldset[data-room-type="${code}"]`).getByRole('button', { name: /^BAR/ }).click();
  await page.getByLabel('First name').fill('Last');
  await page.getByLabel('Last name').fill(uniqueName('Room'));
  await page.getByRole('button', { name: 'Continue' }).click();
  await expect(page.getByTestId('wizard-total')).toBeVisible();
  return page;
}
