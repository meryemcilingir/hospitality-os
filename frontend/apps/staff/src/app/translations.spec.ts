import en from '../../public/i18n/en.json';
import tr from '../../public/i18n/tr.json';

type Translations = { readonly [key: string]: string | Translations };

/** `{ a: { b: 'x' } }` → `{ 'a.b': 'x' }`. */
function flatten(translations: Translations, prefix = ''): Record<string, string> {
  return Object.entries(translations).reduce<Record<string, string>>((flat, [key, value]) => {
    const path = prefix ? `${prefix}.${key}` : key;
    return typeof value === 'string' ? { ...flat, [path]: value } : { ...flat, ...flatten(value, path) };
  }, {});
}

const parameters = (text: string) => [...text.matchAll(/\{\{\s*(\w+)\s*\}\}/g)].map((match) => match[1]).sort();

/**
 * Same words in both languages on purpose: abbreviations of the trade (OOO, VIP…), placeholders and words Turkish
 * borrowed unchanged. Anything else identical in EN and TR is a text nobody translated.
 */
const SAME_IN_BOTH = new Set([
  'board.cleanliness.short.unknown',
  'board.operational.short.OutOfOrder',
  'board.operational.short.OutOfService',
  'board.privacy.short.DoNotDisturb',
  'board.privacy.short.MakeUpRoom',
  'board.flags.vip',
  'opsTimeline.values.priority.Normal',
  'maintenance.priority.Normal',
  'frontDesk.folio.charge',
  'demoNotice.label',
]);

describe('staff translations (TR complete, task 2.12)', () => {
  const english = flatten(en as Translations);
  const turkish = flatten(tr as Translations);

  it('every English text has a Turkish one and no Turkish text is left over', () => {
    expect(Object.keys(turkish).sort()).toEqual(Object.keys(english).sort());
  });

  it('no text is empty', () => {
    expect(Object.entries({ ...english, ...turkish }).filter(([, text]) => !text.trim())).toEqual([]);
  });

  it('Turkish texts use the same parameters as the English ones', () => {
    const mismatched = Object.entries(english).filter(
      ([key, text]) => parameters(text).join() !== parameters(turkish[key] ?? '').join(),
    );
    expect(mismatched).toEqual([]);
  });

  it('nothing is left in English in the Turkish file', () => {
    const untranslated = Object.entries(english).filter(
      ([key, text]) => text === turkish[key] && !SAME_IN_BOTH.has(key),
    );
    expect(untranslated).toEqual([]);
  });
});
