import { APIRequestContext, expect, Page, request as playwrightRequest, test, WebSocketRoute } from '@playwright/test';
import { randomUUID } from 'node:crypto';

/**
 * Live Room Board and Ops Timeline (tasks 2.5, 2.6) against the real stack. A second session — the receptionist
 * through the API, as another workstation would — changes a room; the board in the browser must show it.
 * Test data (walk-ins) is created here through the public API; the seed stays as it is.
 */
const receptionist = { email: 'reception@aurora.test', password: 'Aurora-Demo-2026!' };
/** BAR of the template hotel (scripts/seed/dev-seed.sql). */
const BAR_RATE_PLAN = '0193c000-0000-7000-8000-000000000701';

interface BoardRoom {
  roomId: string;
  number: string;
  occupancy: string;
  cleanliness: string | null;
  operational: string;
  arrivalToday: boolean;
}

/** The "other workstation": an API session of its own (own refresh cookie, own access token). */
async function apiSession(baseURL: string): Promise<APIRequestContext> {
  const anonymous = await playwrightRequest.newContext({ baseURL });
  const login = await anonymous.post('/api/sessions', { data: receptionist });
  expect(login.ok()).toBeTruthy();
  const { accessToken } = (await login.json()) as { accessToken: string };
  await anonymous.dispose();
  return playwrightRequest.newContext({ baseURL, extraHTTPHeaders: { Authorization: `Bearer ${accessToken}` } });
}

async function board(api: APIRequestContext): Promise<{ businessDate: string; rooms: BoardRoom[] }> {
  const response = await api.get('/api/insights/room-board');
  expect(response.ok()).toBeTruthy();
  return response.json();
}

const isReady = (room: BoardRoom) => room.cleanliness === 'Clean' || room.cleanliness === 'Inspected';

/**
 * A vacant, in-service room without an arrival today, clean ones first. The demo hotel is busy, so a room that is not
 * clean yet is taken with the front desk's documented override (F1).
 */
async function freeRoom(api: APIRequestContext, except: string[] = []): Promise<BoardRoom & { businessDate: string }> {
  // FrontDesk owns the business date; right after a night audit (F-5) the board may still be on the old date, and its
  // "arrival today" flags with it — a room booked for the new day would look free. Wait until the board caught up.
  const businessDate = ((await (await api.get('/api/business-day')).json()) as { date: string }).date;
  await expect.poll(async () => (await board(api)).businessDate, { timeout: 30_000 }).toBe(businessDate);
  const { rooms } = await board(api);
  const candidates = rooms.filter(
    (candidate) =>
      candidate.occupancy === 'Vacant' &&
      candidate.operational === 'InService' &&
      !candidate.arrivalToday &&
      !except.includes(candidate.roomId),
  );
  const room = candidates.find(isReady) ?? candidates[0];
  if (!room) {
    throw new Error('No vacant room left in the template hotel; reset the database (docker compose down -v).');
  }
  return { ...room, businessDate };
}

async function walkIn(api: APIRequestContext, room: BoardRoom, businessDate: string): Promise<string> {
  const departure = new Date(`${businessDate}T00:00:00Z`);
  departure.setUTCDate(departure.getUTCDate() + 1);
  const response = await api.post('/api/stays/walk-in', {
    headers: { 'Idempotency-Key': randomUUID() },
    data: {
      roomId: room.roomId,
      departure: departure.toISOString().slice(0, 10),
      ratePlanId: BAR_RATE_PLAN,
      adults: 1,
      children: 0,
      booker: { firstName: 'Test', lastName: 'Walk-in', language: 'en', email: null, phone: null, vipLevel: 0 },
      overrideReason: isReady(room) ? null : 'E2E: room released before cleaning',
    },
  });
  expect(response.status(), await response.text()).toBe(201);
  return ((await response.json()) as { id: string }).id;
}

async function signIn(page: Page, path: string): Promise<void> {
  await page.goto('/login');
  await page.getByLabel('Email').fill(receptionist.email);
  await page.getByLabel('Password').fill(receptionist.password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/$/);
  await page.goto(path);
  await expect(page.getByRole('status').filter({ hasText: 'Live' })).toBeVisible();
}

const cell = (page: Page, number: string) => page.locator(`hos-room-cell button[data-room="${number}"]`);

test('a check-out in another session shows on the board in under a second', async ({ page, baseURL }) => {
  const api = await apiSession(baseURL ?? '');
  const room = await freeRoom(api);
  const stayId = await walkIn(api, room, room.businessDate);

  await signIn(page, '/room-board');
  // Right after a night audit (F-5 runs before this file) the outbox works through hundreds of events first.
  await expect(cell(page, room.number)).toHaveAttribute('data-occupancy', 'Occupied', { timeout: 30_000 });

  // The change happens when the check-out commits (its response). From then on the outbox (woken by NOTIFY), the
  // Insights projection and the SignalR hint must reach the screen in under a second. The total from sending the
  // request (including the multi-module check-out transaction itself) is reported too.
  const sent = Date.now();
  let committed = 0;
  const checkOut = api
    .post(`/api/stays/${stayId}/check-out`, { headers: { 'Idempotency-Key': randomUUID() } })
    .then((response) => {
      committed = Date.now();
      return response;
    });
  await expect(cell(page, room.number)).toHaveAttribute('data-occupancy', 'Vacant', { timeout: 5_000 });
  const visible = Date.now();
  expect((await checkOut).ok()).toBeTruthy();
  await expect(cell(page, room.number)).toHaveAttribute('data-cleanliness', 'Dirty');

  const afterCommit = Math.max(0, visible - committed);
  const total = visible - sent;
  test
    .info()
    .annotations.push({ type: 'board latency', description: `${afterCommit} ms after commit, ${total} ms total` });
  console.log(`Live Room Board: check-out visible ${afterCommit} ms after the commit (${total} ms from the request)`);
  expect(afterCommit).toBeLessThan(1_000);

  // The Ops Timeline tells the same story in words.
  await page.getByRole('link', { name: 'Ops Timeline' }).click();
  await expect(page.getByText(`Room ${room.number} checked out`).first()).toBeVisible();
  await api.dispose();
});

test('after the connection drops and returns, the board catches up with what it missed', async ({ page, baseURL }) => {
  const api = await apiSession(baseURL ?? '');
  const room = await freeRoom(api);

  // Proxy the hub's WebSocket so the test can cut it; while "offline", negotiation fails too (no fallback transport).
  let offline = false;
  const sockets: WebSocketRoute[] = [];
  await page.routeWebSocket(/\/hubs\/ops/, (socket) => {
    if (offline) {
      void socket.close();
      return;
    }
    socket.connectToServer();
    sockets.push(socket);
  });
  await page.route(/\/hubs\/ops\/negotiate/, (route) =>
    offline ? route.abort('internetdisconnected') : route.fallback(),
  );

  await signIn(page, '/room-board');
  await expect(cell(page, room.number)).toHaveAttribute('data-occupancy', 'Vacant');

  offline = true;
  await Promise.all(sockets.splice(0).map((socket) => socket.close()));
  await expect(page.getByRole('status').filter({ hasText: /Reconnecting|Offline/ })).toBeVisible();

  // Changed while the browser is disconnected: the realtime hint cannot reach it.
  const stayId = await walkIn(api, room, room.businessDate);
  // Deliberate wait: proves the absence of an update while offline (nothing to wait for instead).
  // eslint-disable-next-line playwright/no-wait-for-timeout
  await page.waitForTimeout(1_500);
  await expect(cell(page, room.number)).toHaveAttribute('data-occupancy', 'Vacant');

  // Back online: SignalR reconnects, the store reloads the board (resync) and the cell shows the missed change.
  offline = false;
  await expect(page.getByRole('status').filter({ hasText: 'Live' })).toBeVisible({ timeout: 40_000 });
  await expect(cell(page, room.number)).toHaveAttribute('data-occupancy', 'Occupied');

  // Leave the hotel as found (the guest leaves again), so the suite can run repeatedly on the same data.
  await api.post(`/api/stays/${stayId}/check-out`, { headers: { 'Idempotency-Key': randomUUID() } });
  await api.dispose();
});
