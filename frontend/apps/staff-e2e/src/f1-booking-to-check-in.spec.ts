import { APIRequestContext, expect, Page, test } from '@playwright/test';
import { addDays, apiSession, signIn, uniqueName, users } from './support/staff';

/**
 * F-1 Booking to check-in (apps-pages-and-flows.md §4): the receptionist searches availability, books BAR for two
 * nights from today, assigns a room, checks the guest in; the folio is opened (event) and the board shows the room
 * occupied. The QR code of the flow belongs to guest access (task 3.1) and is not part of v0.1's front desk yet.
 */
test('F-1 a receptionist books, assigns a room and checks the guest in', async ({ page, baseURL }) => {
  const lastName = uniqueName('Flow');
  const api = await apiSession(baseURL ?? '');
  const types = await typesWithARoomReady(api);
  await api.dispose();
  await signIn(page, users.receptionist);

  // Search availability: today (the business date) for two nights.
  await page.getByRole('navigation').getByRole('link', { name: 'Front Desk' }).click();
  await expect(page.getByRole('heading', { name: 'Front Desk', level: 1 })).toBeVisible();
  await page.getByRole('link', { name: 'New reservation' }).click();
  const arrival = await page.getByLabel('Arrival', { exact: true }).inputValue();
  await page.getByLabel('Departure', { exact: true }).fill(addDays(arrival, 2));
  await page.getByRole('button', { name: 'Search availability' }).click();

  // A room type that still has rooms and a clean vacant room right now, at the best available rate.
  const bookable = page
    .locator(types.map((type) => `fieldset[data-room-type="${type}"]`).join(', '))
    .filter({ hasText: 'left' })
    .first();
  await expect(bookable).toBeVisible();
  await bookable.getByRole('button', { name: /^BAR/ }).click();

  await page.getByLabel('First name').fill('Fiona');
  await page.getByLabel('Last name').fill(lastName);
  await page.getByLabel('Expected arrival').fill('15:30');
  await page.getByRole('button', { name: 'Continue' }).click();
  await expect(page.getByTestId('wizard-total')).toBeVisible();
  await page.getByRole('button', { name: 'Book' }).click();

  // Reservation detail: confirmed, no room yet → assign the first suggested room.
  await expect(page.getByRole('heading', { name: `Fiona ${lastName}`, level: 1 })).toBeVisible();
  await expect(page.getByTestId('reservation-status')).toHaveText('Confirmed');
  await expect(page.getByTestId('reservation-eta')).toHaveText('15:30');
  await page.getByRole('button', { name: 'Assign room' }).click();
  // Today's arrival: rooms the guest can enter now are listed first.
  const suggestion = page.locator('button[data-room][data-vacant="true"]').first();
  const room = (await suggestion.getAttribute('data-room')) as string;
  await suggestion.click();
  await expect(page.getByTestId('line-room')).toContainText(`Room ${room}`);

  // Check-in; a room that is not clean yet asks for the documented override (F1).
  await page.getByRole('button', { name: 'Check in' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('button', { name: 'Check in' }).click();
  await confirmOverrideIfAsked(page);
  await expect(dialog).toBeHidden();
  await expect(page.getByTestId('reservation-status')).toHaveText('In house');

  // The stay has a folio (opened by Billing from the check-in event) and the board shows the room occupied.
  await page.getByRole('link', { name: 'Open stay' }).click();
  await expect(page.getByTestId('stay-status')).toHaveText('In house');
  await expect(page.getByText('No entries yet. Room charges are posted by the night audit.')).toBeVisible({
    timeout: 10_000,
  });
  await page.getByRole('navigation').getByRole('link', { name: 'Room Board' }).click();
  await expect(page.locator(`hos-room-cell button[data-room="${room}"]`)).toHaveAttribute('data-occupancy', 'Occupied');
});

/** The suggested room may still be waiting for housekeeping: then the dialog asks for a reason (audited override). */
async function confirmOverrideIfAsked(page: Page): Promise<void> {
  const reason = page.getByRole('dialog').getByLabel('Reason');
  const outcome = await Promise.race([
    reason.waitFor({ state: 'visible' }).then(() => 'override' as const),
    page
      .getByRole('dialog')
      .waitFor({ state: 'hidden' })
      .then(() => 'done' as const),
  ]);
  if (outcome === 'override') {
    await reason.fill('Guest agreed to wait for the final touch-up');
    await page.getByRole('dialog').getByRole('button', { name: 'Check in anyway' }).click();
  }
}

/** Room types with a vacant, clean, in-service room that no arrival is waiting for (the board). */
async function typesWithARoomReady(api: APIRequestContext): Promise<string[]> {
  const board = (await (await api.get('/api/insights/room-board')).json()) as {
    rooms: {
      roomTypeCode: string;
      occupancy: string;
      cleanliness: string;
      operational: string;
      arrivalToday: boolean;
    }[];
  };
  const types = board.rooms
    .filter(
      (room) =>
        room.occupancy === 'Vacant' &&
        room.operational === 'InService' &&
        !room.arrivalToday &&
        (room.cleanliness === 'Clean' || room.cleanliness === 'Inspected'),
    )
    .map((room) => room.roomTypeCode);
  if (types.length === 0) {
    throw new Error('No clean vacant room in the demo hotel; reset the database (docker compose down -v).');
  }
  return [...new Set(types)];
}
