import { execFileSync } from 'node:child_process';
import { join } from 'node:path';
import { workspaceRoot } from '@nx/devkit';

/**
 * Reads the Docker Compose stack's database for checks no endpoint exposes (the module outboxes, performance-measurements.md
 * §1; the history of cleaning tasks, H6). Runs `psql` inside the postgres container as the bootstrap superuser, so it
 * sees every tenant's rows; the API is not involved. Returns one string per row, columns separated by `|`.
 */
export function psql(sql: string): string[] {
  const output = execFileSync(
    'docker',
    [
      'compose',
      'exec',
      '-T',
      'postgres',
      'sh',
      '-c',
      'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -tA -F "|" -c "$0"',
      sql,
    ],
    { cwd: join(workspaceRoot, '..'), encoding: 'utf8', stdio: ['ignore', 'pipe', 'inherit'] },
  );
  return output
    .split('\n')
    .map((line) => line.trim())
    .filter((line) => line.length > 0);
}

let schemas: string[] | undefined;

function outboxSchemas(): string[] {
  schemas ??= psql(
    "SELECT table_schema FROM information_schema.tables WHERE table_name = 'outbox_messages' ORDER BY 1",
  );
  return schemas;
}

const allOutboxes = (columns: string) =>
  outboxSchemas()
    .map((schema) => `SELECT '${schema}' AS outbox, ${columns} FROM "${schema}".outbox_messages`)
    .join(' UNION ALL ');

/** The newest `occurred_at` over all outboxes (an ISO timestamp), the mark before a measured action. */
export function outboxMark(): string {
  return psql(`SELECT coalesce(max(occurred_at), now())::text FROM (${allOutboxes('occurred_at')}) m`)[0];
}

/** Messages still waiting for delivery (Pending or Processing) in all outboxes. */
export function outboxPending(): number {
  return Number(psql(`SELECT count(*) FROM (${allOutboxes('status')}) m WHERE status IN ('Pending', 'Processing')`)[0]);
}

export interface OutboxDrain {
  events: number;
  /** First event published → last event processed. */
  drainMs: number;
  /** Per outbox: events and the longest wait from published to processed. */
  outboxes: { outbox: string; events: number; maxWaitMs: number }[];
}

/** How the events published after `mark` were drained; call when {@link outboxPending} is 0. */
export function outboxDrain(mark: string): OutboxDrain {
  const rows = psql(
    `SELECT outbox, count(*), round(extract(epoch FROM max(processed_at - occurred_at)) * 1000),
            round(extract(epoch FROM max(max(processed_at)) OVER () - min(min(occurred_at)) OVER ()) * 1000)
     FROM (${allOutboxes('occurred_at, processed_at')}) m
     WHERE occurred_at > '${mark}'::timestamptz
     GROUP BY outbox ORDER BY outbox`,
  ).map((line) => line.split('|'));
  return {
    events: rows.reduce((sum, row) => sum + Number(row[1]), 0),
    drainMs: rows.length > 0 ? Number(rows[0][3]) : 0,
    outboxes: rows.map((row) => ({ outbox: row[0], events: Number(row[1]), maxWaitMs: Number(row[2]) })),
  };
}
