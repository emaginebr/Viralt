// T028 (feature 011): the three locale files have the same keys, and every Instagram text (catalog,
// builder and cards) exists in pt, en and es. The Instagram tasks have one flow only ("Abrir no
// Instagram", then "Já fiz"): no text about how the action is checked.
import pt from '../../public/locales/pt/translation.json';
import en from '../../public/locales/en/translation.json';
import es from '../../public/locales/es/translation.json';

type Tree = { [key: string]: string | Tree };

/** Every leaf key of a locale file, as `a.b.c`. */
const flatten = (tree: Tree, prefix = ''): string[] =>
  Object.entries(tree).flatMap(([key, value]) => {
    const path = prefix ? `${prefix}.${key}` : key;
    return typeof value === 'string' ? [path] : flatten(value, path);
  });

const valueAt = (tree: Tree, path: string): string | Tree | undefined =>
  path.split('.').reduce<string | Tree | undefined>(
    (node, key) => (node && typeof node === 'object' ? node[key] : undefined),
    tree,
  );

const LOCALES: Array<[string, Tree]> = [['pt', pt as unknown as Tree], ['en', en as unknown as Tree], ['es', es as unknown as Tree]];

const INSTAGRAM_KEYS = [
  'instagramFollow', 'instagramVisitProfile', 'instagramLike', 'instagramComment', 'instagramTagFriends',
  'instagramShare', 'instagramPublishPost',
];

/** Refusal codes of the removed Instagram proof flow: no message is kept for them. */
const REMOVED_CODES = [
  'PROOF_REQUIRED', 'INVALID_PROOF_URL', 'INVALID_INSTAGRAM_HANDLE', 'INSTAGRAM_HANDLE_TAKEN', 'INSTAGRAM_HANDLE_LOCKED',
  'HANDLE_REQUIRED', 'PROOF_REQUIRED_post', 'PROOF_REQUIRED_print',
];

describe('locale files (T028)', () => {
  it('pt, en and es have exactly the same keys', () => {
    const ptKeys = flatten(pt as unknown as Tree).sort();
    const enKeys = flatten(en as unknown as Tree).sort();
    const esKeys = flatten(es as unknown as Tree).sort();
    expect(enKeys.filter((key) => !ptKeys.includes(key)), 'keys only in en').toEqual([]);
    expect(ptKeys.filter((key) => !enKeys.includes(key)), 'keys missing in en').toEqual([]);
    expect(esKeys.filter((key) => !ptKeys.includes(key)), 'keys only in es').toEqual([]);
    expect(ptKeys.filter((key) => !esKeys.includes(key)), 'keys missing in es').toEqual([]);
  });

  it.each(LOCALES)('%s has the name, default label and CTA of the 7 Instagram actions', (_language, locale) => {
    INSTAGRAM_KEYS.forEach((key) => {
      expect(valueAt(locale, `entryActions.${key}.name`), `${key}.name`).toBeTruthy();
      expect(valueAt(locale, `entryActions.${key}.defaultLabel`), `${key}.defaultLabel`).toBeTruthy();
      const cta = valueAt(locale, `entryActions.${key}.cta`) ?? valueAt(locale, `entryActions.${key}.cta_other`);
      expect(cta, `${key}.cta`).toBeTruthy();
    });
    expect(valueAt(locale, 'entryActions.categories.instagram')).toBe('Instagram');
    expect(valueAt(locale, 'entryActions.instagramFollow.cta')).toContain('{{handle}}');
    expect(valueAt(locale, 'entryActions.instagramTagFriends.cta_other')).toContain('{{count}}');
  });

  it.each(LOCALES)('%s has the step 1 of every Instagram action, 57 included', (_language, locale) => {
    INSTAGRAM_KEYS.forEach((key) => {
      const step1 = valueAt(locale, `instagram.trust.step1.${key}`) ?? valueAt(locale, `instagram.trust.step1.${key}_other`);
      expect(step1, `step1.${key}`).toBeTruthy();
    });
    ['step2', 'done', 'hint', 'registering'].forEach((key) => expect(valueAt(locale, `instagram.trust.${key}`), key).toBeTruthy());
    expect(valueAt(locale, 'instagram.openTargetHome')).toBeTruthy();
  });

  it.each(LOCALES)('%s has no text of the removed verification / proof flow', (_language, locale) => {
    expect(valueAt(locale, 'instagram.verification')).toBeUndefined();
    expect(valueAt(locale, 'instagram.proof')).toBeUndefined();
    expect(valueAt(locale, 'campaignBuilder.entries.summaryIgTrust')).toBeUndefined();
    expect(valueAt(locale, 'campaignBuilder.entries.summaryIgProof')).toBeUndefined();
    expect(valueAt(locale, 'campaignBuilder.entries.fields.mandatoryProofNote')).toBeUndefined();
    expect(valueAt(locale, 'entryActions.instagramShare.ctaStory')).toBeUndefined();
    REMOVED_CODES.forEach((code) => expect(valueAt(locale, `entryMethod.errors.${code}`), code).toBeUndefined());
    const submissionKeys = Object.keys((valueAt(locale, 'participantList.submissions') ?? {}) as Tree);
    expect(submissionKeys.filter((key) => key.startsWith('ig'))).toEqual([]);
    // Nothing in the Instagram texts talks about checking, trust, proof or moderation.
    const instagramTexts = flatten(valueAt(locale, 'instagram') as Tree).map((path) => String(valueAt(locale, `instagram.${path}`)));
    instagramTexts.forEach((text) => {
      expect(text).not.toMatch(/comprovante|confian|conferir|confere|modera|proof|trust|verif|comprobante/i);
    });
  });

  it.each(LOCALES)('%s: the feature 011 plural keys use {{count}} (pt uses "_one" for 0 and 1)', (_language, locale) => {
    const pluralOne = [
      'campaignBuilder.entries.summaryIgFriends_one',
      'campaignBuilder.entries.stats.approved_one',
      'campaignBuilder.entries.stats.pending_one',
      'campaignBuilder.entries.stats.rejected_one',
      'campaignBuilder.entries.fields.igMinMentionsHint_one',
      'entryActions.instagramTagFriends.cta_one',
      'instagram.friends_one',
      'instagram.trust.step1.instagramTagFriends_one',
    ];
    pluralOne.forEach((path) => {
      const value = valueAt(locale, path);
      expect(value, path).toBeTruthy();
      expect(String(value), path).toContain('{{count}}');
      expect(String(value), path).not.toMatch(/(^|\D)1(\D|$)/);
    });
  });

  it('pt counts render the real number: 0 and 1 use "_one" with {{count}}', async () => {
    const { createInstance } = await import('i18next');
    const i18n = createInstance();
    await i18n.init({ lng: 'pt', resources: { pt: { translation: pt } }, interpolation: { escapeValue: false } });
    expect(i18n.t('campaignBuilder.entries.stats.pending', { count: 1 })).toBe('1 pendente');
    expect(i18n.t('campaignBuilder.entries.stats.rejected', { count: 1 })).toBe('1 recusado');
    expect(i18n.t('campaignBuilder.entries.stats.approved', { count: 0 })).toBe('0 concluído');
    expect(i18n.t('campaignBuilder.entries.stats.approved', { count: 12 })).toBe('12 concluídos');
  });

  it('pt keeps the approved texts of the design (components.md §39)', () => {
    const tree = pt as unknown as Tree;
    expect(valueAt(tree, 'instagram.open')).toBe('Abrir no Instagram');
    expect(valueAt(tree, 'instagram.trust.done')).toBe('Já fiz');
    expect(valueAt(tree, 'instagram.trust.step1.instagramPublishPost')).toBe('Publique no seu perfil com as hashtags e a marcação.');
    expect(valueAt(tree, 'campaignBuilder.entries.fields.onceOnly')).toBe('Uma vez por participante');
  });
});
