import { Page } from '@playwright/test';
import { expect, test } from './support/fixtures';
import {
  apiSession,
  assignRoom,
  BAR_RATE_PLAN,
  book,
  businessDate,
  addDays,
  idempotencyHeaders,
  signIn,
  uniqueName,
  users,
} from './support/staff';

/**
 * F-2 Check-out to clean room (apps-pages-and-flows.md §4, tasks 2.2 and 2.7): the receptionist checks a guest out →
 * the departure task appears on the housekeeper's phone (360 px, live, at the top because a guest arrives in that room
 * today) → the housekeeper takes, starts and completes it with thumb-sized buttons → the supervisor inspects → the
 * board shows the room Inspected and the front desk is told the room is ready for today's arrival. The room is the
 * test's own (ownRooms), so it does not depend on what else the suite did to the template hotel.
 */
test('F-2 check-out to clean room: phone task, inspection, the front desk sees the room ready', async ({
  browser,
  page,
  baseURL,
  ownRooms,
}) => {
  test.setTimeout(120_000);
  const room = (await ownRooms(1)).room(0);
  const desk = await apiSession(baseURL ?? '', users.receptionist);
  const today = await businessDate(desk);

  // A VIP guest in the room, leaving today (walk-in), and the next guest expected in the same room this morning.
  const walkIn = await desk.post('/api/stays/walk-in', {
    headers: idempotencyHeaders(),
    data: {
      roomId: room.roomId,
      departure: addDays(today, 1),
      ratePlanId: BAR_RATE_PLAN,
      adults: 1,
      children: 0,
      booker: {
        firstName: 'E2E',
        lastName: uniqueName('Leaving'),
        language: 'en',
        email: null,
        phone: null,
        vipLevel: 1,
      },
      overrideReason: null,
    },
  });
  expect(walkIn.status(), await walkIn.text()).toBe(201);
  const stayId = ((await walkIn.json()) as { id: string }).id;

  // The housekeeper's phone, open on "My tasks" before anything happens.
  const phone = await browser.newContext({ viewport: { width: 360, height: 800 }, hasTouch: true, isMobile: true });
  const housekeeper = await phone.newPage();
  await signIn(housekeeper, users.housekeeper);
  await housekeeper.goto('/housekeeping/my-tasks');
  await expect(housekeeper.getByRole('heading', { name: 'My tasks', level: 1 })).toBeVisible();
  await expect(housekeeper.getByRole('status').filter({ hasText: 'Live' })).toBeAttached();

  // Receptionist: open the stay, check out.
  await signIn(page, users.receptionist);
  await page.goto(`/stays/${stayId}`);
  await page.getByRole('button', { name: 'Check out' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('button', { name: /^(Check out|Take payment and check out)$/ }).click();
  await expect(dialog).toBeHidden();

  // The next guest: booked for today with an early ETA, assigned to the room once F7 has released it.
  const arrival = await book(desk, room, today, 1, uniqueName('Arriving'), '06:00:00');
  await assignRoom(desk, arrival, room.roomId);

  // The departure task arrives on the phone without a reload, first among the open tasks, with the ETA.
  const claimable = housekeeper.getByRole('region', { name: /Open — take one/ });
  const card = claimable.locator(`[data-task-room="${room.number}"]`);
  await expect(card).toBeVisible({ timeout: 15_000 });
  await expect(card.getByTestId('task-arrival')).toContainText('Arrival 06:00');
  await expect(claimable.locator('[data-task-room]').first()).toHaveAttribute('data-task-room', room.number);

  // One hand: every step is one large button (≥ 44 px), in the thumb's reach.
  await tapStep(housekeeper, `Take room ${room.number}`);
  await tapStep(housekeeper, `Start room ${room.number}`);
  await expect(
    housekeeper.getByRole('region', { name: /In progress/ }).locator(`[data-task-room="${room.number}"]`),
  ).toBeVisible();
  await tapStep(housekeeper, `Room ${room.number} is clean`);
  await expect(housekeeper.locator(`[data-task-room="${room.number}"]`)).toHaveCount(0);

  // The supervisor inspects (the demo hotel requires inspection).
  const office = await browser.newContext({ viewport: { width: 1440, height: 900 } });
  const supervisor = await office.newPage();
  await signIn(supervisor, users.hkSupervisor);
  await supervisor.goto('/housekeeping/tasks');
  const inspection = supervisor.getByRole('region', { name: /Awaiting inspection/ });
  await inspection.getByRole('button', { name: `Room ${room.number} passes` }).click();
  await expect(inspection.locator(`[data-task-room="${room.number}"]`)).toHaveCount(0);

  // Front desk: the board shows the room inspected, and the bell says it is ready for today's arrival.
  await page.goto('/room-board');
  await expect(page.locator(`hos-room-cell button[data-room="${room.number}"]`)).toHaveAttribute(
    'data-cleanliness',
    'Inspected',
    { timeout: 10_000 },
  );
  const bell = page.getByTestId('notification-bell');
  await expect(bell).toHaveAccessibleName(/unread/, { timeout: 10_000 });
  await bell.click();
  const ready = page
    .getByRole('menu')
    .locator('[data-kind="room-ready"]')
    .filter({ hasText: `Room ${room.number}` });
  await expect(ready).toContainText(`Room ${room.number} is ready for today's arrival`);
  await ready.click();
  await expect(page).toHaveURL(/\/front-desk$/);

  await phone.close();
  await office.close();
  await desk.dispose();
});

async function tapStep(phone: Page, name: string): Promise<void> {
  const button = phone.getByRole('button', { name });
  await expect(button).toBeEnabled();
  const box = await button.boundingBox();
  expect(box?.height ?? 0).toBeGreaterThanOrEqual(44);
  expect(box?.width ?? 0).toBeGreaterThanOrEqual(44);
  await button.tap();
}
