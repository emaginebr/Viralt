// T046/T047 (US4): preview of the public page built from the builder form, in memory.
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { buildPreviewModel } from '../Services/campaignPreviewModel';
import { publicService } from '../Services/publicService';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import CampaignPreview from '../Components/CampaignPreview';
import type { CampaignInfo } from '../types/campaign';
import type { CampaignBrandInfo } from '../types/brand';
import type { CampaignBuilderFormState } from '../types/campaignBuilder';
import type { EntryMethodFormItem } from '../types/campaignEntry';

// react-i18next: t() returns the key.
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const entry = (overrides: Partial<EntryMethodFormItem> = {}): EntryMethodFormItem => ({
  key: 'a',
  entryType: ENTRY_ACTION_TYPE.VISIT_PAGE,
  title: 'Visite nosso site',
  entries: 1,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  targetUrl: 'https://example.com',
  ...overrides,
});

/** Brand with a logo (feature 015: the campaign logo is the brand logo). */
const BRAND_WITH_LOGO: CampaignBrandInfo = { brandId: 3, name: 'Café Bom', logoImageUrl: 'https://cdn.example/viralt/brand.png' };

const form = (overrides: Partial<CampaignBuilderFormState> = {}): CampaignBuilderFormState => ({
  basic: {
    title: '  Ganhe um ano de café  ',
    description: 'Participe!',
    startTime: '',
    endTime: '',
    timezone: 'America/Sao_Paulo',
    entryType: 1,
    winnerCount: 1,
    password: '',
  },
  login: { nameRequired: true, emailRequired: true, phoneRequired: true, requireEmailVerification: false },
  appearance: {
    themePrimaryColor: '#c2185b',
    themeSecondaryColor: '#10b981',
    themeBgColor: '',
    themeFont: '',
    topImage: null,
    bgImage: null,
    bgImageMode: 1,
    bgOverlay: 2,
    customCss: '',
  },
  settings: {
    termsUrl: 'https://example.com/terms',
    redirectUrl: '',
    geoCountries: '',
    blockVpn: false,
    welcomeEmailEnabled: false,
    welcomeEmailSubject: '',
    welcomeEmailBody: '',
    gaTrackingId: '',
    fbPixelId: '',
    tiktokPixelId: '',
    gtmId: '',
  },
  entryItems: [
    entry({ key: 'a', title: 'Primeira', entries: 2, mandatory: true, unlockAfterPoints: 3 }),
    entry({ key: 'b', title: 'Segunda', entryId: 42, unlockAfterPoints: 4 }),
  ],
  prizeItems: [
    { key: 1, title: 'Prêmio B', description: '', image: null, quantity: 1, prizeType: 0, couponCode: '', sortOrder: 2 },
    { key: 2, title: 'Prêmio A', description: 'Café', image: null, quantity: 3, prizeType: 0, couponCode: '', sortOrder: 1 },
  ],
  ...overrides,
});

describe('buildPreviewModel', () => {
  it('maps the form to the props of CampaignPageView', () => {
    const model = buildPreviewModel(form());

    expect(model.campaign).toMatchObject({
      title: 'Ganhe um ano de café',
      description: 'Participe!',
      phoneRequired: true,
      termsUrl: 'https://example.com/terms',
      isPublished: true,
      status: 2,
    });
    expect(model.themePrimaryColor).toBe('#c2185b');
    // '' = brand default background (feature 006): nothing is applied on the preview container.
    expect(model.themeBgColor).toBeNull();
    expect(model.participant.registered).toBe(false);
    expect(model.leaderboard).toEqual([]);
    expect(model.campaignOpen).toBe(true);
  });

  it('keeps the entry order; unsaved items get negative ids; unlock > 0 is locked', () => {
    const model = buildPreviewModel(form());

    expect(model.entryMethods.map((e) => [e.entryMethodId, e.title, e.points, e.sortOrder])).toEqual([
      [-1, 'Primeira', 2, 0],
      [42, 'Segunda', 1, 1],
    ]);
    // A mandatory action is always unlocked from the start.
    expect(model.entryMethods[0].unlockAfterPoints).toBe(0);
    expect(model.entryStates.get(-1)).toEqual({ state: 'available', pointsMissing: 0 });
    expect(model.entryStates.get(42)).toEqual({ state: 'locked', pointsMissing: 4 });
    expect(model.entryMethods[1].url).toBe('https://example.com');
  });

  it('sorts the prizes by sortOrder, as the public page does', () => {
    const model = buildPreviewModel(form());
    expect(model.prizes.map((p) => p.title)).toEqual(['Prêmio A', 'Prêmio B']);
    expect(model.prizes[0].description).toBe('Café');
    expect(model.prizes[1].description).toBeNull();
  });

  it('takes the fields without a form control from the loaded campaign', () => {
    const base = { campaignId: 9, status: 3, topImage: 'https://img/top.png', totalParticipants: 12, slug: 'cafe' } as CampaignInfo;
    const model = buildPreviewModel(form(), base);
    expect(model.campaign).toMatchObject({ campaignId: 9, status: 3, totalParticipants: 12, slug: 'cafe' });
    // Images come from the form now (feature 007), never from the loaded campaign.
    expect(model.campaign.topImage).toBe('');
    expect(model.campaign.topImageUrl).toBeNull();
  });

  // T031 (feature 007): images are shown by URL; only the key goes to the campaign fields.
  // Feature 015 (R7): the logo is the brand logo, never a campaign field.
  it('uses the brand logo and the form image url of the prizes (key kept apart)', () => {
    const key = 'campaigns/7/0123456789abcdef0123456789abcdef.png';
    const model = buildPreviewModel(form({
      prizeItems: [
        { key: 1, title: 'Prêmio', description: '', image: { key, url: 'https://cdn.example/viralt/p.png' }, quantity: 1, prizeType: 0, couponCode: '', sortOrder: 1 },
        { key: 2, title: 'Antigo', description: '', image: { key: 'https://old.example/p.jpg', url: null }, quantity: 1, prizeType: 0, couponCode: '', sortOrder: 2 },
      ],
    }), null, { brand: BRAND_WITH_LOGO });

    expect(model.campaign.logoImage).toBeNull();
    expect(model.campaign.logoImageUrl).toBe('https://cdn.example/viralt/brand.png');
    expect(model.prizes.map((p) => [p.image, p.imageUrl])).toEqual([
      [key, 'https://cdn.example/viralt/p.png'],
      ['https://old.example/p.jpg', 'https://old.example/p.jpg'],
    ]);
  });

  it('takes the cover, the background and its options from the form', () => {
    const model = buildPreviewModel(form({
      appearance: {
        ...form().appearance,
        topImage: { key: 'campaigns/7/a.webp', url: 'https://cdn.example/a.webp' },
        bgImage: { key: 'https://old.example/b.jpg', url: null },
        bgImageMode: 2,
        bgOverlay: 3,
      },
    }));
    expect(model.campaign).toMatchObject({
      topImage: 'campaigns/7/a.webp',
      topImageUrl: 'https://cdn.example/a.webp',
      bgImage: 'https://old.example/b.jpg',
      bgImageUrl: 'https://old.example/b.jpg',
      bgImageMode: 2,
      bgOverlay: 3,
    });
    expect(model.campaign.logoImageUrl).toBeNull();
  });
});

describe('CampaignPreview', () => {
  const spies = () => [
    vi.spyOn(publicService, 'getCampaignDetails'),
    vi.spyOn(publicService, 'getCampaign'),
    vi.spyOn(publicService, 'getLeaderboard'),
    vi.spyOn(publicService, 'getMyEntries'),
    vi.spyOn(publicService, 'register'),
    vi.spyOn(publicService, 'completeEntry'),
    vi.spyOn(publicService, 'trackView'),
  ];

  afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it('renders the page inside an inert region, without calling publicService or the network', async () => {
    const serviceSpies = spies();
    const fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);

    render(<CampaignPreview model={buildPreviewModel(form())} variant="panel" />);

    const region = screen.getByRole('region', { name: 'campaignBuilder.preview.regionLabel' });
    const content = within(region).getByTestId('campaign-preview-content');
    expect(content).toHaveAttribute('inert');
    // Same layout as the public page: title, tasks (in order), prizes and terms. `hidden: true`:
    // the content is inert (out of the accessibility tree in the browser).
    expect(within(content).getByRole('heading', { level: 1, hidden: true })).toHaveTextContent('Ganhe um ano de café');
    const tasks = within(content)
      .getAllByRole('article', { hidden: true })
      .filter((node) => node.getAttribute('aria-labelledby')?.startsWith('em-'));
    expect(tasks.map((task) => task.textContent)).toEqual([
      expect.stringContaining('Primeira'),
      expect.stringContaining('Segunda'),
    ]);
    // Feature 012: the compact row shows the short lock reason.
    expect(within(content).getByText('entryMethod.state.lockedRow')).toBeInTheDocument();
    expect(within(content).getByText('public.terms_read')).toBeInTheDocument();

    // Feature 012: the preview shows the visitor's compact rows (no action, no disclosure), and a
    // click on a task (inert in the browser) still does nothing in preview mode.
    expect(within(content).queryAllByRole('button', { name: /entryActions\.visitPage\.cta/, hidden: true })).toHaveLength(0);
    const openSpy = vi.spyOn(window, 'open').mockImplementation(() => null);
    await userEvent.click(within(content).getByText('Primeira'));
    expect(openSpy).not.toHaveBeenCalled();

    await new Promise((resolve) => setTimeout(resolve, 0));
    serviceSpies.forEach((spy) => expect(spy).not.toHaveBeenCalled());
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it('shows the brand logo and the prize images by URL, never a bare key (T031, feature 015)', () => {
    const key = 'campaigns/7/0123456789abcdef0123456789abcdef.png';
    const model = buildPreviewModel(form({
      prizeItems: [
        { key: 1, title: 'Com URL', description: '', image: { key, url: 'https://cdn.example/viralt/p.png' }, quantity: 1, prizeType: 0, couponCode: '', sortOrder: 1 },
        { key: 2, title: 'Sem URL', description: '', image: { key, url: null }, quantity: 1, prizeType: 0, couponCode: '', sortOrder: 2 },
      ],
    }), null, { brand: BRAND_WITH_LOGO });
    render(<CampaignPreview model={model} variant="panel" />);

    const content = screen.getByTestId('campaign-preview-content');
    const sources = Array.from(content.querySelectorAll('img')).map((img) => img.getAttribute('src'));
    expect(sources).toContain('https://cdn.example/viralt/brand.png');
    expect(sources).toContain('https://cdn.example/viralt/p.png');
    expect(sources).not.toContain(key);
  });

  it('a brand without logo: no logo image, the initial and "por {marca}" (feature 015)', () => {
    const model = buildPreviewModel(form({ prizeItems: [] }), null, { brand: { ...BRAND_WITH_LOGO, logoImageUrl: null } });
    render(<CampaignPreview model={model} variant="panel" />);

    const content = screen.getByTestId('campaign-preview-content');
    const sources = Array.from(content.querySelectorAll('img')).map((img) => img.getAttribute('src'));
    expect(sources).not.toContain('https://cdn.example/viralt/brand.png');
    expect(within(content).getAllByText('public.brand.by').length).toBeGreaterThan(0);
  });

  it('shows placeholders when the title and the task list are empty', () => {
    render(
      <CampaignPreview
        model={buildPreviewModel(form({ basic: { ...form().basic, title: '' }, entryItems: [] }))}
        variant="panel"
      />,
    );
    expect(screen.getByText('campaignBuilder.preview.titlePlaceholder')).toBeInTheDocument();
    expect(screen.getByText('campaignBuilder.preview.emptyTasks')).toBeInTheDocument();
  });

  it('"Ver preview" opens a full-screen modal; Esc closes it and the focus returns to the button', async () => {
    const user = userEvent.setup();
    render(<CampaignPreview model={buildPreviewModel(form())} variant="button" />);

    const button = screen.getByRole('button', { name: 'campaignBuilder.preview.open' });
    expect(button).toHaveAttribute('aria-haspopup', 'dialog');
    await user.click(button);

    const dialog = await screen.findByRole('dialog');
    expect(within(dialog).getByRole('region', { name: 'campaignBuilder.preview.regionLabel' })).toBeInTheDocument();
    expect(within(dialog).getByTestId('campaign-preview-content')).toHaveAttribute('inert');

    await user.keyboard('{Escape}');
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    await waitFor(() => expect(button).toHaveFocus());
  });
});
