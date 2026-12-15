import { APIRequestContext, expect, Page, request as playwrightRequest } from '@playwright/test';
import { randomUUID } from 'node:crypto';

/** Users of the dev seed (scripts/seed/dev-seed.sql); password for all: local only. */
const PASSWORD = 'Aurora-Demo-2026!';
export const users = {
  receptionist: { email: 'reception@aurora.test', password: PASSWORD },
  frontOffice: { email: 'frontoffice@aurora.test', password: PASSWORD },
  owner: { email: 'owner@aurora.test', password: PASSWORD },
  hkSupervisor: { email: 'hk.supervisor@aurora.test', password: PASSWORD },
  housekeeper: { email: 'housekeeper@aurora.test', password: PASSWORD },
  maintenance: { email: 'maintenance@aurora.test', password: PASSWORD },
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

/** BAR of the template hotel (scripts/seed/dev-seed.sql). */
export const BAR_RATE_PLAN = '0193c000-0000-7000-8000-000000000701';

export interface BoardRoom {
  roomId: string;
  number: string;
  roomTypeId: string;
  occupancy: string;
  cleanliness: string | null;
  operational: string;
  arrivalToday: boolean;
  flags: string[];
}

export async function boardRooms(api: APIRequestContext): Promise<BoardRoom[]> {
  const response = await api.get('/api/insights/room-board');
  expect(response.ok()).toBeTruthy();
  return ((await response.json()) as { rooms: BoardRoom[] }).rooms;
}

/** A vacant, in-service, clean room that nobody arrives in today (the demo hotel is busy: fail loudly when none is left). */
export async function quietRoom(api: APIRequestContext, except: string[] = []): Promise<BoardRoom> {
  const room = (await boardRooms(api)).find(
    (candidate) =>
      candidate.occupancy === 'Vacant' &&
      candidate.operational === 'InService' &&
      !candidate.arrivalToday &&
      (candidate.cleanliness === 'Clean' || candidate.cleanliness === 'Inspected') &&
      !except.includes(candidate.roomId),
  );
  if (!room) {
    throw new Error('No quiet room left in the template hotel; reset the database (docker compose down -v).');
  }
  return room;
}

/** Books one room of the room's type for `[arrival, arrival + nights)` through the API (BAR, 1 adult). */
export async function book(
  api: APIRequestContext,
  room: BoardRoom,
  arrival: string,
  nights: number,
  lastName: string,
  expectedArrivalTime: string | null = null,
): Promise<{ reservationId: string; lineId: string }> {
  const response = await api.post('/api/reservations', {
    headers: idempotencyHeaders(),
    data: {
      arrival,
      departure: addDays(arrival, nights),
      source: 'Phone',
      expectedArrivalTime,
      booker: { firstName: 'E2E', lastName, language: 'en', vipLevel: 0 },
      lines: [{ roomTypeId: room.roomTypeId, ratePlanId: BAR_RATE_PLAN, adults: 1, children: 0 }],
    },
  });
  expect(response.status(), await response.text()).toBe(201);
  const body = (await response.json()) as { id: string; lines: { id: string }[] };
  return { reservationId: body.id, lineId: body.lines[0]?.id ?? '' };
}

/** Assigns the room; retries while an early leaver's nights are still being released (F7 is asynchronous). */
export async function assignRoom(
  api: APIRequestContext,
  booking: { reservationId: string; lineId: string },
  roomId: string,
): Promise<void> {
  await expect
    .poll(
      async () =>
        (
          await api.put(`/api/reservations/${booking.reservationId}/lines/${booking.lineId}/room`, {
            data: { roomId, allowTypeChange: false },
          })
        ).status(),
      { timeout: 15_000 },
    )
    .toBe(200);
}

/**
 * Books `[arrival, arrival + nights)` in a room type that still has availability (the demo hotel is busy; earlier runs
 * and blocks use some up) and assigns a room of that type that is free on those nights and not blocked.
 */
export async function bookQuietRoom(
  api: APIRequestContext,
  arrival: string,
  nights: number,
  lastName: string,
): Promise<{ room: BoardRoom; booking: { reservationId: string; lineId: string } }> {
  const rooms = (await boardRooms(api)).filter(
    (room) => room.operational === 'InService' && !room.flags.includes('Conflict'),
  );
  for (const typeId of new Set(rooms.map((room) => room.roomTypeId))) {
    const response = await api.post('/api/reservations', {
      headers: idempotencyHeaders(),
      data: {
        arrival,
        departure: addDays(arrival, nights),
        source: 'Phone',
        booker: { firstName: 'E2E', lastName, language: 'en', vipLevel: 0 },
        lines: [{ roomTypeId: typeId, ratePlanId: BAR_RATE_PLAN, adults: 1, children: 0 }],
      },
    });
    if (response.status() !== 201) {
      continue; // sold out for these nights: try another type
    }
    const body = (await response.json()) as { id: string; lines: { id: string }[] };
    const booking = { reservationId: body.id, lineId: body.lines[0]?.id ?? '' };
    for (const room of rooms.filter((candidate) => candidate.roomTypeId === typeId)) {
      const assigned = await api.put(`/api/reservations/${booking.reservationId}/lines/${booking.lineId}/room`, {
        data: { roomId: room.roomId, allowTypeChange: false },
      });
      if (assigned.status() === 200) {
        return { room, booking };
      }
    }
  }
  throw new Error(
    'No room type with availability left in the template hotel; reset the database (docker compose down -v).',
  );
}
