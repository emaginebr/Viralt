// T046 (US5): only pt, en and es are supported. A saved or browser language outside the list
// (e.g. 'fr', the removed French locale) must resolve to pt, the default.
import type { i18n as I18nInstance } from 'i18next';

// Translations are not fetched: the i18next backend answers with a one-key namespace. It must not be
// empty, because i18next only sets resolvedLanguage for a language that has some translation.
vi.mock('i18next-http-backend', () => ({
  default: {
    type: 'backend',
    init: (): void => undefined,
    read: (language: string, _namespace: string, callback: (error: unknown, data: object) => void): void =>
      callback(null, { languageCode: language }),
  },
}));

const setBrowserLanguages = (languages: string[]): void => {
  Object.defineProperty(window.navigator, 'languages', { value: languages, configurable: true });
  Object.defineProperty(window.navigator, 'language', { value: languages[0], configurable: true });
};

/** Imports a fresh src/i18n.tsx (it initializes i18next on import) and waits for the init. */
const loadI18n = async (): Promise<I18nInstance> => {
  vi.resetModules();
  const { default: i18n } = await import('../i18n');
  await vi.waitFor(() => expect(i18n.isInitialized).toBe(true));
  return i18n;
};

describe('i18n supported languages', () => {
  beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
    document.cookie = 'i18next=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/';
    document.documentElement.removeAttribute('lang');
  });

  it("falls back to pt when the saved language is 'fr'", async () => {
    localStorage.setItem('i18nextLng', 'fr');
    setBrowserLanguages(['fr-FR', 'fr']);

    const i18n = await loadI18n();

    expect(i18n.resolvedLanguage).toBe('pt');
    expect(document.documentElement.lang).toBe('pt-BR');
  });

  it('accepts a regional browser language (pt-BR) as pt', async () => {
    setBrowserLanguages(['pt-BR']);

    const i18n = await loadI18n();

    expect(i18n.resolvedLanguage).toBe('pt');
  });

  it('keeps a saved supported language (es)', async () => {
    localStorage.setItem('i18nextLng', 'es');
    setBrowserLanguages(['fr-FR', 'fr']);

    const i18n = await loadI18n();

    expect(i18n.resolvedLanguage).toBe('es');
    expect(document.documentElement.lang).toBe('es');
  });

  it('maps unsupported codes to pt in getLangInfo', async () => {
    const { getLangInfo, SUPPORTED_LANGUAGES } = await import('../i18n');

    expect([...SUPPORTED_LANGUAGES]).toEqual(['pt', 'en', 'es']);
    expect(getLangInfo('fr').code).toBe('pt');
    expect(getLangInfo('en-US').code).toBe('en');
  });
});
