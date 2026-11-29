import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';
import LanguageDetector from 'i18next-browser-languagedetector';
import HttpApi from 'i18next-http-backend';

/** Supported languages (constitution VI). pt is the default and the fallback. */
export const SUPPORTED_LANGUAGES = ['pt', 'en', 'es'] as const;

export const DEFAULT_LANGUAGE = 'pt';

export interface LangInfo {
  code: string;
  flag: string;
  nameKey: string;
}

// Maps a language code (pt-BR, en-US, es...) to the i18next code and its flag.
// Anything outside pt/en/es falls back to pt.
export const getLangInfo = (lngCode: string): LangInfo => {
  const code = (lngCode || '').split('-')[0];
  switch (code) {
    case 'en':
      return { code: 'en', flag: 'gb.svg', nameKey: 'language_english' };
    case 'es':
      return { code: 'es', flag: 'es.svg', nameKey: 'language_spanish' };
    default:
      return { code: 'pt', flag: 'br.svg', nameKey: 'language_portuguese' };
  }
};

i18n
  .use(HttpApi) // Loads translations from /public/locales
  .use(LanguageDetector) // Detects user language
  .use(initReactI18next) // Passes i18n instance to react-i18next
  .init({
    supportedLngs: [...SUPPORTED_LANGUAGES],
    // A saved or browser language outside the list (e.g. 'fr') resolves to pt.
    fallbackLng: DEFAULT_LANGUAGE,
    // pt-BR, en-US, es-AR... are accepted and resolve to pt, en, es.
    nonExplicitSupportedLngs: true,
    // Only /locales/{pt,en,es} exist: do not request region files such as /locales/pt-BR.
    load: 'languageOnly',
    debug: import.meta.env.DEV, // Enable debug output in development
    detection: {
      order: ['querystring', 'cookie', 'localStorage', 'sessionStorage', 'navigator', 'htmlTag'],
      caches: ['localStorage', 'cookie'],
    },
    backend: {
      loadPath: '/locales/{{lng}}/translation.json', // Path to translation files
    },
    interpolation: {
      escapeValue: false, // React already safes from xss
    },
  });

// Keeps <html lang> in sync with the active language (WCAG 3.1.1), on startup and on every change.
// resolvedLanguage comes first: it is always one of pt/en/es, even when the requested code was not.
const syncHtmlLang = (lng?: string) => {
  if (typeof document === 'undefined') return;
  const code = getLangInfo(i18n.resolvedLanguage || lng || i18n.language || DEFAULT_LANGUAGE).code;
  document.documentElement.lang = code === 'pt' ? 'pt-BR' : code;
};

i18n.on('languageChanged', syncHtmlLang);
i18n.on('initialized', () => syncHtmlLang());
syncHtmlLang(i18n.language);

export default i18n;
