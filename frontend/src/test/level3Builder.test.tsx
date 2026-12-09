// T043 (US6, feature 009): the 6 level 3 actions in the builder — catalog (49 available since
// feature 010, only 14 and 15 "Em breve"), round trip of the new fields (survey included), summaries
// and the inert preview.
import { render, screen, within } from '@testing-library/react';
import CampaignPageView from '../Components/CampaignPageView';
import {
  ENTRY_ACTION_CATALOG, ENTRY_ACTION_TYPE, getEntryActionKind,
} from '../Services/entryActionCatalog';
import { buildPreviewModel } from '../Services/campaignPreviewModel';
import { hasEntryMethodErrors } from '../Services/entryMethodValidation';
import {
  DEFAULT_APPEARANCE, DEFAULT_BASIC, DEFAULT_LOGIN, DEFAULT_SETTINGS, toEntryFormItem, toEntryPayload,
} from '../Pages/CampaignBuilderPage/formState';
import type { EntryMethod, EntryMethodFormItem, EntrySurveyOption } from '../types/campaignEntry';
import type { PrizeFormItem } from '../types/campaignBuilder';

vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const T = ENTRY_ACTION_TYPE;

const saved = (overrides: Partial<EntryMethod>): EntryMethod => ({
  entryId: 1, campaignId: 9, entryType: T.VISIT_PAGE, title: 'Tarefa', entries: 2, daily: false, mandatory: false,
  unlockAfterPoints: 0, sortOrder: 0, targetUrl: null, icon: null,
  ...overrides,
});

const SURVEY = {
  questions: [
    { id: 'q1', text: 'Onde?', kind: 'text' as const, required: true, options: [] as EntrySurveyOption[] },
    { id: 'q2', text: 'Sabor', kind: 'single' as const, required: false, options: [{ id: 'o1', text: 'A' }, { id: 'o2', text: 'B' }] },
  ],
};

const LEVEL3: EntryMethod[] = [
  saved({ entryId: 3, entryType: T.REFER_A_FRIEND, title: 'Indique', referralLimit: 5 }),
  saved({ entryId: 4, entryType: T.NEWSLETTER_SUBSCRIPTION, title: 'Newsletter', entryLabel: 'Quero novidades.' }),
  saved({ entryId: 5, entryType: T.UPLOAD_FILE, title: 'Foto', instructions: 'Envie uma foto.' }),
  saved({ entryId: 16, entryType: T.MANUAL_PURCHASE, title: 'Compra', instructions: 'Nota fiscal', entryLabel: 'Número do pedido' }),
  saved({ entryId: 46, entryType: T.SURVEY, title: 'Pesquisa', instructions: 'Rápida', survey: SURVEY }),
  saved({ entryId: 47, entryType: T.LOYALTY_BONUS, title: 'Fidelidade', minPreviousCampaigns: 3 }),
];

describe('catalog (US6)', () => {
  it('has 55 available actions (feature 011) and only Shopify (14) and WooCommerce (15) "Em breve"', () => {
    expect(ENTRY_ACTION_CATALOG.filter((action) => action.available)).toHaveLength(55);
    expect(ENTRY_ACTION_CATALOG.filter((action) => !action.available).map((action) => action.type)).toEqual([14, 15]);
  });
});

describe('round trip of the level 3 fields', () => {
  it('loads and saves every own field back unchanged', () => {
    LEVEL3.forEach((entry, index) => {
      const item = toEntryFormItem(entry, 'America/Sao_Paulo');
      const payload = toEntryPayload(item, 9, index, 'America/Sao_Paulo');
      expect(payload).toMatchObject({
        entryType: entry.entryType,
        title: entry.title,
        entries: entry.entries,
        entryLabel: entry.entryLabel ?? null,
        instructions: entry.instructions ?? null,
        referralLimit: entry.referralLimit ?? null,
        minPreviousCampaigns: entry.minPreviousCampaigns ?? null,
        survey: entry.survey ?? null,
      });
      expect(hasEntryMethodErrors([item])).toBe(false);
    });
  });

  it('never sends a daily once-only action nor a mandatory referral', () => {
    const referral = toEntryFormItem(saved({ entryType: T.REFER_A_FRIEND, daily: true, mandatory: true }), null);
    expect(referral).toMatchObject({ daily: false, mandatory: false });
    const payload = toEntryPayload({ ...referral, daily: true, mandatory: true }, 9, 0, '');
    expect(payload).toMatchObject({ daily: false, mandatory: false });
    const newsletter = toEntryPayload({ ...toEntryFormItem(LEVEL3[1], null), daily: true }, 9, 0, '');
    expect(newsletter.daily).toBe(false);
  });

  it('keeps the options of a text question only in memory (saved as [])', () => {
    const item: EntryMethodFormItem = {
      ...toEntryFormItem(LEVEL3[4], null),
      survey: { questions: [{ id: 'q9', text: 'Texto', kind: 'text', required: true, options: [{ id: 'o9', text: 'Esquecida' }] }] },
    };
    expect(toEntryPayload(item, 9, 0, '').survey).toEqual({
      questions: [{ id: 'q9', text: 'Texto', kind: 'text', required: true, options: [] }],
    });
  });

  it('the editor copy does not change the loaded survey', () => {
    const item = toEntryFormItem(LEVEL3[4], null);
    item.survey?.questions[0].options.push({ id: 'x', text: 'x' });
    expect(LEVEL3[4].survey?.questions[0].options).toHaveLength(0);
  });

  it('the other kinds send the level 3 fields as null', () => {
    const payload = toEntryPayload(toEntryFormItem(saved({ targetUrl: 'https://a.example', referralLimit: 3 }), null), 9, 0, '');
    expect(payload).toMatchObject({ referralLimit: null, minPreviousCampaigns: null, survey: null });
  });
});

describe('preview of the 6 cards', () => {
  // Feature 012 (US5, FR-018): the preview is the one-column page of a visitor, so the level 3
  // tasks are compact rows (title, points, badges) without action or form, 4 + "Ver todas".
  it('renders every level 3 task as an inert visitor row (no form, no submit, no participant link)', () => {
    const form = {
      basic: { ...DEFAULT_BASIC, title: 'Café' },
      login: DEFAULT_LOGIN,
      appearance: DEFAULT_APPEARANCE,
      settings: DEFAULT_SETTINGS,
      entryItems: LEVEL3.map((entry) => toEntryFormItem(entry, null)),
      prizeItems: [] as PrizeFormItem[],
    };
    const model = buildPreviewModel(form);
    expect(model.entryMethods.map((entry) => getEntryActionKind(entry.entryType)))
      .toEqual(['referral', 'newsletter', 'upload', 'purchase', 'survey', 'loyalty']);
    expect(model.entryMethods[4].survey).toEqual(SURVEY);

    render(
      <div>
        <CampaignPageView
          mode="preview"
          campaign={model.campaign}
          prizes={model.prizes}
          entryMethods={model.entryMethods}
          entryStates={model.entryStates}
          participant={model.participant}
          leaderboard={model.leaderboard}
          pendingMandatory={model.pendingMandatory}
          campaignOpen={model.campaignOpen}
          idPrefix="pv-"
        />
      </div>,
    );

    const articles = screen.getAllByRole('article', { hidden: true });
    expect(articles.map((article) => within(article).getByRole('heading', { level: 3, hidden: true }).textContent))
      .toEqual([
        expect.stringContaining('Indique'),
        expect.stringContaining('Newsletter'),
        expect.stringContaining('Foto'),
        expect.stringContaining('Compra'),
        expect.stringContaining('Pesquisa'),
        expect.stringContaining('Fidelidade'),
      ]);
    // The referral row keeps its "per referral" points badge.
    expect(within(articles[0]).getByText('entryMethod.referral.pointsBadge')).toBeInTheDocument();
    // No body in the preview: no form control, no submit, no referral link of a participant.
    articles.forEach((article) => {
      expect(article.querySelectorAll('input, textarea, select, button, a')).toHaveLength(0);
    });
    expect(screen.queryByDisplayValue(/\?ref=/)).not.toBeInTheDocument();
    // A visitor sees 4 tasks and "Ver todas as 6 tarefas".
    expect(screen.getAllByRole('article')).toHaveLength(4);
    expect(screen.getByRole('button', { name: /public\.tasks_show_all/ })).toHaveAttribute('aria-expanded', 'false');
  });
});
