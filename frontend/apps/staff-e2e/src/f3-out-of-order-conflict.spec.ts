import { expect, test } from './support/fixtures';
import { addDays, apiSession, assignRoom, book, businessDate, signIn, uniqueName, users } from './support/staff';

/**
 * F-3 Out of order with conflict (apps-pages-and-flows.md §4, tasks 2.4 and 2.7): the maintenance supervisor blocks a
 * room that a reservation for tomorrow is assigned to → the out-of-order screen lists the affected reservation (M2) →
 * the receptionist's bell reports the conflict → from the notification the receptionist opens the reservation and moves
 * it to another room → the conflict is gone from both screens. (The matrix gives `rooms.set-ooo` to the supervisor, not
 * the technician of the flow text — maintenance.md §3.) Two rooms of a type of the test's own (ownRooms): the blocked one
 * and the one the reservation moves to.
 */
test('F-3 out of order: the block lists the affected reservation, the front desk is notified and reassigns', async ({
  browser,
  page,
  baseURL,
  ownRooms,
}) => {
  test.setTimeout(120_000);
  const own = await ownRooms(2);
  const room = own.room(0);
  const spare = own.room(1);
  const desk = await apiSession(baseURL ?? '', users.receptionist);
  const today = await businessDate(desk);
  const arrival = addDays(today, 1);
  const booking = await book(desk, room, arrival, 2, uniqueName('Conflict'));
  await assignRoom(desk, booking, room.roomId);
  const confirmation = (
    (await (await desk.get(`/api/reservations/${booking.reservationId}`)).json()) as {
      confirmationNumber: string;
    }
  ).confirmationNumber;

  // The receptionist is at work before the block (the bell must update live).
  await signIn(page, users.receptionist);

  // Maintenance supervisor: block the room for three nights (AC broken).
  const office = await browser.newContext({ viewport: { width: 1440, height: 900 } });
  const supervisor = await office.newPage();
  await signIn(supervisor, users.maintenance);
  await supervisor.goto('/maintenance/rooms');
  await supervisor.getByRole('button', { name: 'Block a room' }).click();
  const dialog = supervisor.getByRole('dialog');
  // Dialog content sees the component library's defaults (provided on the lazy app route, not in the root config).
  await expect(dialog.locator('mat-form-field').first()).toHaveClass(/mat-form-field-appearance-outline/);
  await dialog.getByRole('radio', { name: 'Out of order' }).check();
  await dialog.getByRole('combobox', { name: 'Room' }).click();
  await supervisor.getByRole('option', { name: room.number, exact: true }).click();
  await dialog.getByLabel('From').fill(today);
  await dialog.getByLabel('Until (exclusive)').fill(addDays(arrival, 2));
  await dialog.getByLabel('Reason').fill('AC broken');
  await dialog.getByRole('button', { name: 'Block room' }).click();
  await expect(dialog).toBeHidden();

  // The block lists the reservation it affects (confirmation number, no guest name).
  const block = supervisor.locator(`[data-period-room="${room.number}"]`);
  await expect(block).toHaveAttribute('data-state', 'OutOfOrder');
  await expect(block.locator(`[data-confirmation="${confirmation}"]`)).toBeVisible({ timeout: 15_000 });

  // Front desk: the bell reports the conflict; the notification opens the reservation.
  const bell = page.getByTestId('notification-bell');
  await expect(bell).toHaveAccessibleName(/unread/, { timeout: 15_000 });
  await bell.click();
  const conflict = page
    .getByRole('menu')
    .locator('[data-kind="conflict"]')
    .filter({ hasText: `Room ${room.number} is out of order` });
  await expect(conflict).toBeVisible();
  await conflict.click();
  await expect(page).toHaveURL(new RegExp(`/reservations/${booking.reservationId}$`));

  // The reservation shows the block; the receptionist moves it to another room from the suggestions
  // (free for the reservation's nights; a guest may still be in it today).
  const line = page.getByTestId('line-room');
  await expect(line).toContainText('Out of order');
  await line.getByRole('button', { name: 'Change room' }).click();
  const suggestion = page.getByRole('group', { name: 'Free rooms of this type' }).locator('button[data-room]').first();
  await expect(suggestion).toHaveAttribute('data-room', spare.number);
  await suggestion.click();
  await expect(line).toContainText(`Room ${spare.number}`);
  await expect(line).not.toContainText('Out of order');

  // The conflict is gone from the maintenance screen too.
  await expect(block.locator('[data-testid="block-conflicts"]')).toHaveCount(0, { timeout: 15_000 });

  await office.close();
  await desk.dispose();
});
