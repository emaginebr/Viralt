// T041 (feature 010): the texts of the e-mail actions, pages and notices exist in pt, en and es with
// the same keys and the same interpolation fields; pt uses the approved texts (components.md §36).
import pt from '../../public/locales/pt/translation.json';
import en from '../../public/locales/en/translation.json';
import es from '../../public/locales/es/translation.json';

type Tree = { [key: string]: string | Tree };

/** `a.b.c` → value, for every leaf under `root`. */
const flatten = (tree: Tree, prefix = ''): Map<string, string> => {
  const out = new Map<string, string>();
  Object.entries(tree).forEach(([key, value]) => {
    const path = prefix ? `${prefix}.${key}` : key;
    if (typeof value === 'string') out.set(path, value);
    else flatten(value, path).forEach((leaf, leafPath) => out.set(leafPath, leaf));
  });
  return out;
};

const pick = (locale: unknown, path: string): Tree =>
  path.split('.').reduce<Tree>((node, key) => (node[key] as Tree) ?? {}, locale as Tree);

/** Feature 010 sections of the translation files. */
const SECTIONS = [
  'confirmEmail',
  'auth',
  'entryMethod.confirmEmail',
  'entryMethod.emailInvite',
];

const fieldsOf = (text: string): string[] => [...text.matchAll(/\{\{(\w+)\}\}/g)].map((m) => m[1]).sort();

describe('feature 010 texts (T041)', () => {
  it.each(SECTIONS)('%s has the same keys and interpolation fields in pt, en and es', (section) => {
    const base = flatten(pick(pt, section));
    expect(base.size).toBeGreaterThan(0);
    [en, es].forEach((locale) => {
      const other = flatten(pick(locale, section));
      expect([...other.keys()].sort()).toEqual([...base.keys()].sort());
      base.forEach((text, key) => {
        expect(fieldsOf(other.get(key) ?? ''), `${section}.${key}`).toEqual(fieldsOf(text));
        expect((other.get(key) ?? '').trim(), `${section}.${key}`).not.toBe('');
      });
    });
  });

  it('uses the approved pt texts', () => {
    const text = (path: string): string => {
      const value = path.split('.').reduce<unknown>(
        (node, key) => (node && typeof node === 'object' ? (node as Record<string, unknown>)[key] : undefined),
        pt,
      );
      return typeof value === 'string' ? value : '';
    };
    expect(text('entryMethod.state.waitingEmail')).toBe('Confirme seu e-mail para liberar esta tarefa.');
    expect(text('entryMethod.confirmEmail.send')).toBe('Enviar link de confirmação');
    expect(text('entryMethod.confirmEmail.wait')).toBe('Você poderá reenviar em {{count}} s.');
    expect(text('entryMethod.emailInvite.resultTitle')).toBe('Resultado do envio');
    expect(text('entryMethod.emailInvite.status.ALREADY_INVITED')).toBe('Não enviado: já recebeu um convite para esta campanha.');
    expect(text('confirmEmail.publicBannerTitle')).toBe('Confirme seu e-mail para começar a ganhar pontos');
    expect(text('auth.confirmEmail.bannerTitle')).toBe('Confirme seu e-mail');
    expect(text('campaignBuilder.login.emailLockedByVerification'))
      .toBe('Obrigatório porque a campanha exige confirmação de e-mail.');
  });
});
