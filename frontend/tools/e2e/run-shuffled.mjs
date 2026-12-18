// Runs the staff E2E suite in a random order, several rounds, one test per Playwright run, without retries: proof that no
// test depends on what another test did to the shared template hotel before it (e2e-shuffled.yml). Playwright itself
// always runs files in name order and tests in source order, so the order is decided here.
//
//   node tools/e2e/run-shuffled.mjs [--rounds 5] [--seed 12345] [-- <extra playwright args>]
//
// The seed is printed; the same seed gives the same orders again. Exit code 1 when any test failed in any round.
import { spawnSync } from 'node:child_process';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const workspace = join(fileURLToPath(new URL('.', import.meta.url)), '..', '..');
const config = join('apps', 'staff-e2e', 'playwright.config.mts');

const args = process.argv.slice(2);
const separator = args.indexOf('--');
const extra = separator >= 0 ? args.slice(separator + 1) : [];
const option = (name, fallback) => {
  const index = args.indexOf(name);
  return index >= 0 && (separator < 0 || index < separator) ? Number(args[index + 1]) : fallback;
};
const rounds = option('--rounds', 5);
const seed = option('--seed', Math.floor(Math.random() * 2 ** 31));

function playwright(playwrightArgs, options = {}) {
  return spawnSync('npx', ['playwright', 'test', '-c', config, ...playwrightArgs], {
    cwd: workspace,
    encoding: 'utf8',
    shell: process.platform === 'win32',
    ...options,
  });
}

/** Every test of the suite: its file, line and full title (unique), from Playwright's own list. */
function listTests() {
  const listed = playwright(['--list', '--reporter=json'], { stdio: ['ignore', 'pipe', 'inherit'] });
  if (listed.status !== 0) {
    throw new Error('playwright --list failed');
  }
  const report = JSON.parse(listed.stdout);
  const tests = [];
  const walk = (suite, path) => {
    const titles = suite.title && !suite.title.endsWith('.ts') ? [...path, suite.title] : path;
    for (const spec of suite.specs ?? []) {
      tests.push({ file: spec.file, line: spec.line, title: [...titles, spec.title].join(' ') });
    }
    for (const child of suite.suites ?? []) {
      walk(child, titles);
    }
  };
  for (const suite of report.suites) {
    walk(suite, []);
  }
  return tests;
}

/** mulberry32: a small seeded random number generator, so an order can be replayed. */
function random(state) {
  return () => {
    state = (state + 0x6d2b79f5) | 0;
    let t = Math.imul(state ^ (state >>> 15), 1 | state);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

function shuffle(items, next) {
  const result = [...items];
  for (let index = result.length - 1; index > 0; index--) {
    const other = Math.floor(next() * (index + 1));
    [result[index], result[other]] = [result[other], result[index]];
  }
  return result;
}

const escape = (text) => text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');

const tests = listTests();
const next = random(seed);
const failures = [];
console.log(`Shuffled E2E: ${tests.length} tests, ${rounds} rounds, seed ${seed}`);

for (let round = 1; round <= rounds; round++) {
  const order = shuffle(tests, next);
  console.log(`\n=== Round ${round}/${rounds} ===`);
  order.forEach((test, index) => {
    const label = `${round}.${String(index + 1).padStart(2, '0')} ${test.file}:${test.line} › ${test.title}`;
    const started = Date.now();
    const run = playwright(
      [
        `${test.file}:${test.line}`,
        '--grep',
        `${escape(test.title)}$`,
        '--retries=0',
        '--reporter=line',
        '--output',
        join('dist', '.playwright', 'shuffled', `round-${round}-${String(index + 1).padStart(2, '0')}`),
        ...extra,
      ],
      { stdio: ['ignore', 'pipe', 'pipe'] },
    );
    const seconds = ((Date.now() - started) / 1000).toFixed(1);
    const ran = /(\d+) passed/.exec(run.stdout ?? '');
    if (run.status === 0 && ran) {
      console.log(`  ok   ${label} (${seconds} s)`);
    } else {
      failures.push(label);
      console.log(`  FAIL ${label} (${seconds} s)\n${run.stdout}\n${run.stderr}`);
    }
  });
}

console.log(
  `\nShuffled E2E: ${rounds} rounds × ${tests.length} tests, seed ${seed}: ${failures.length} failed` +
    (failures.length > 0 ? `\n${failures.map((failure) => `  ${failure}`).join('\n')}` : ''),
);
process.exit(failures.length > 0 ? 1 : 0);
