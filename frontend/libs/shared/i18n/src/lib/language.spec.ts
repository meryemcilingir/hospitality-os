import { directionOf, resolveInitialLanguage } from './language';

describe('resolveInitialLanguage', () => {
  const available = ['en', 'tr'];

  it('saved_supported_language_wins', () => {
    expect(resolveInitialLanguage('tr', ['en-US'], available, 'en')).toBe('tr');
  });

  it('browser_language_is_matched_by_primary_subtag', () => {
    expect(resolveInitialLanguage(null, ['de-DE', 'tr-TR'], available, 'en')).toBe('tr');
  });

  it('unsupported_choices_fall_back_to_the_default', () => {
    expect(resolveInitialLanguage('ru', ['fr-FR'], available, 'en')).toBe('en');
  });

  it('arabic_is_right_to_left', () => {
    expect(directionOf('ar')).toBe('rtl');
    expect(directionOf('tr')).toBe('ltr');
  });
});
