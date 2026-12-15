// Subsets the Material Symbols icon font to the icons the code uses (performance-measurements.md §2).
//
// The full variable font (FILL + wght axes) is 1.1 MB because it carries ~3,800 icons as ligatures. This script scans
// the sources for quoted words, keeps those the font shapes into a single icon glyph (so every literal icon name is
// found, wherever it is written: templates, `icon: '…'` constants, conditionals), and writes a font with only those
// ligatures, the letters they are spelled with and both variation axes. It runs before every build and dev server
// (Nx `dependsOn`), so a new icon is picked up without any list to maintain, and it fails when the result exceeds the
// budget. Tools: HarfBuzz (harfbuzzjs, MIT) for shaping and subsetting, wawoff2 (MIT) for WOFF2.
import { readFileSync, readdirSync, writeFileSync, mkdirSync, statSync } from 'node:fs';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const source = require.resolve(
  '@fontsource-variable/material-symbols-outlined/files/material-symbols-outlined-latin-fill-normal.woff2',
);
const target = join(root, 'libs/shared/design-tokens/src/generated/material-symbols-outlined.woff2');
const budgetBytes = 100 * 1024;
const scanned = ['apps', 'libs'];

/** Every quoted lower-case word in .ts and .html sources (icon names are snake_case). */
function candidateNames() {
  const names = new Set();
  const walk = (directory) => {
    for (const entry of readdirSync(directory, { withFileTypes: true })) {
      const path = join(directory, entry.name);
      if (entry.isDirectory()) {
        if (!['node_modules', 'generated', 'dist', '.angular'].includes(entry.name)) walk(path);
      } else if (/\.(ts|html)$/.test(entry.name) && !entry.name.endsWith('.spec.ts')) {
        for (const match of readFileSync(path, 'utf8').matchAll(/['"`]([a-z][a-z0-9_]{1,40})['"`]/g)) {
          names.add(match[1]);
        }
      }
    }
  };
  scanned.forEach((directory) => walk(join(root, directory)));
  return [...names].sort();
}

async function main() {
  const { default: wawoff2 } = await import('wawoff2');
  const hb = await import('harfbuzzjs');
  const sfnt = new Uint8Array(await wawoff2.decompress(readFileSync(source)));

  // Shaping (high-level API): which candidate words are icon ligatures, and their glyph ids.
  const font = new hb.Font(new hb.Face(new hb.Blob(sfnt), 0));
  const shape = (text) => {
    const buffer = new hb.Buffer();
    buffer.addText(text);
    buffer.guessSegmentProperties();
    hb.shape(font, buffer);
    return buffer.getGlyphInfos().map((glyph) => glyph.codepoint);
  };

  // An icon name shapes into one glyph that is not the glyph of its first letter alone.
  const icons = new Map();
  for (const name of candidateNames()) {
    const glyphs = shape(name);
    if (glyphs.length === 1 && glyphs[0] !== 0 && glyphs[0] !== shape(name[0])[0]) {
      icons.set(name, glyphs[0]);
    }
  }
  if (icons.size === 0) {
    throw new Error('No icon names found in the sources; is the scan broken?');
  }

  // Subsetting (HarfBuzz's subset library, plain C exports): the letters as unicodes (cmap), the icons as glyphs,
  // without layout closure — closure would follow every ligature spelled with the kept letters and bring back all icons.
  const { instance } = await WebAssembly.instantiate(
    readFileSync(require.resolve('harfbuzzjs/dist/harfbuzz-subset.wasm')),
  );
  const c = instance.exports;
  const fontPointer = c.malloc(sfnt.length);
  new Uint8Array(c.memory.buffer, fontPointer, sfnt.length).set(sfnt);
  const HB_MEMORY_MODE_WRITABLE = 2;
  const blob = c.hb_blob_create(fontPointer, sfnt.length, HB_MEMORY_MODE_WRITABLE, 0, 0);
  const face = c.hb_face_create(blob, 0);
  c.hb_blob_destroy(blob);

  const input = c.hb_subset_input_create_or_fail();
  const unicodes = c.hb_subset_input_unicode_set(input);
  const glyphSet = c.hb_subset_input_glyph_set(input);
  for (const character of new Set([...icons.keys()].join(''))) {
    c.hb_set_add(unicodes, character.codePointAt(0));
  }
  for (const glyph of icons.values()) {
    c.hb_set_add(glyphSet, glyph);
  }
  const HB_SUBSET_FLAGS_NO_LAYOUT_CLOSURE = 0x200;
  c.hb_subset_input_set_flags(input, c.hb_subset_input_get_flags(input) | HB_SUBSET_FLAGS_NO_LAYOUT_CLOSURE);
  const subsetFace = c.hb_subset_or_fail(face, input);
  c.hb_subset_input_destroy(input);
  if (!subsetFace) {
    throw new Error('HarfBuzz could not subset the icon font.');
  }
  const subsetBlob = c.hb_face_reference_blob(subsetFace);
  const subset = new Uint8Array(
    c.memory.buffer,
    c.hb_blob_get_data(subsetBlob, 0),
    c.hb_blob_get_length(subsetBlob),
  ).slice();
  c.hb_blob_destroy(subsetBlob);
  c.hb_face_destroy(subsetFace);
  c.hb_face_destroy(face);
  c.free(fontPointer);

  // Self-check: every kept icon still shapes into one glyph, an unused one does not, and the FILL/wght axes remain.
  const checkFace = new hb.Face(new hb.Blob(subset), 0);
  const check = new hb.Font(checkFace);
  const axes = Object.keys(checkFace.getAxisInfos());
  if (!axes.includes('FILL') || !axes.includes('wght')) {
    throw new Error(`The subset icon font lost its variation axes (has: ${axes.join(', ')}).`);
  }
  const shapeSubset = (text) => {
    const buffer = new hb.Buffer();
    buffer.addText(text);
    buffer.guessSegmentProperties();
    hb.shape(check, buffer);
    return buffer.getGlyphInfos().length;
  };
  const broken = [...icons.keys()].filter((name) => shapeSubset(name) !== 1);
  if (broken.length > 0 || (shapeSubset('rocket_launch') === 1 && !icons.has('rocket_launch'))) {
    throw new Error(`The subset icon font is wrong (icons not shaped: ${broken.join(', ') || 'none'}).`);
  }

  const woff2 = Buffer.from(await wawoff2.compress(subset));
  mkdirSync(dirname(target), { recursive: true });
  writeFileSync(target, woff2);

  const kb = (bytes) => `${(bytes / 1024).toFixed(1)} kB`;
  console.log(
    `Icon font: ${icons.size} icons, ${kb(woff2.length)} (full font ${kb(statSync(source).size)}) → ${relative(root, target)}`,
  );
  if (woff2.length > budgetBytes) {
    throw new Error(`The icon font is ${kb(woff2.length)}, over the budget of ${kb(budgetBytes)}.`);
  }
}

main().catch((error) => {
  console.error(error);
  process.exit(1);
});
