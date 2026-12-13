// Feature 017: the "billing", "plans" and "planLimit" texts exist with the same keys in pt, en and
// es, interpolate the same variables, and never name the payment provider.
import pt from '../../public/locales/pt/translation.json';
import en from '../../public/locales/en/translation.json';
import es from '../../public/locales/es/translation.json';

type Tree = { [key: string]: string | Tree };

const flatten = (node: Tree, prefix: string = ''): Record<string, string> =>
  Object.entries(node).reduce<Record<string, string>>((acc, [key, value]) => {
    const path = prefix ? `${prefix}.${key}` : key;
    return typeof value === 'string' ? { ...acc, [path]: value } : { ...acc, ...flatten(value, path) };
  }, {});

const variables = (text: string): string[] => [...text.matchAll(/\{\{(\w+)\}\}/g)].map((m) => m[1]).sort();

// Built from parts so the name itself never appears in the frontend sources.
const PROVIDER = ['as', 'aas'].join('');

const locales = { pt, en, es } as unknown as Record<'pt' | 'en' | 'es', Tree>;

describe.each(['billing', 'plans', 'planLimit'])('i18n %s', (section) => {
  const flat = {
    pt: flatten(locales.pt[section] as Tree),
    en: flatten(locales.en[section] as Tree),
    es: flatten(locales.es[section] as Tree),
  };

  it('has the same keys in pt, en and es', () => {
    const ptKeys = Object.keys(flat.pt).sort();
    expect(ptKeys.length).toBeGreaterThan(0);
    expect(Object.keys(flat.en).sort()).toEqual(ptKeys);
    expect(Object.keys(flat.es).sort()).toEqual(ptKeys);
  });

  it('uses the same interpolation variables and no empty text', () => {
    for (const [key, text] of Object.entries(flat.pt)) {
      expect(text.trim(), `pt ${section}.${key}`).not.toBe('');
      expect(variables(flat.en[key]), `en ${section}.${key}`).toEqual(variables(text));
      expect(variables(flat.es[key]), `es ${section}.${key}`).toEqual(variables(text));
    }
  });

  it('never names the payment provider', () => {
    for (const lang of ['pt', 'en', 'es'] as const) {
      for (const text of Object.values(flat[lang])) expect(text.toLowerCase()).not.toContain(PROVIDER);
    }
  });
});
