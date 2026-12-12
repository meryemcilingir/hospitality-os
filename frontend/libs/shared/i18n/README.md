# shared-i18n

Transloco (Q6) behind `provideI18n({ availableLanguages, defaultLanguage, storageKey })`: runtime language switch
(`LanguageService.use`), start language from the saved choice or the browser, `<html lang dir>` (RTL for Arabic),
translations from `/i18n/<lang>.json`. Components import `TranslocoPipe` / `TranslocoDirective` from here.
