// T042 (feature 007, US2): campaign background — classes and styles by mode and layer, options
// hidden without a background, preview equal to the page and legacy links still shown.
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import CampaignBackground, { cssImageUrl } from '../Components/CampaignBackground';
import CampaignPreview from '../Components/CampaignPreview';
import AppearanceStep from '../Pages/CampaignBuilderPage/steps/AppearanceStep';
import PublicCampaignPage from '../Pages/PublicCampaignPage';
import { DEFAULT_APPEARANCE, DEFAULT_BASIC, DEFAULT_LOGIN, DEFAULT_SETTINGS } from '../Pages/CampaignBuilderPage/formState';
import { buildPreviewModel } from '../Services/campaignPreviewModel';
import { publicService } from '../Services/publicService';
import type { CampaignInfo } from '../types/campaign';
import type { EntryMethodData } from '../types/campaignEntry';
import type { BuilderAppearanceValues, CampaignBuilderFormState } from '../types/campaignBuilder';

// react-i18next: t() returns the key.
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({
      t,
      i18n: { language: 'pt', resolvedLanguage: 'pt', changeLanguage: () => Promise.resolve() },
      ready: true,
    }),
  };
});

const BG_URL = 'https://cdn.example/viralt/campaigns/7/0123456789abcdef0123456789abcdef.webp';
const BG_KEY = 'campaigns/7/0123456789abcdef0123456789abcdef.webp';

const layers = (root: HTMLElement = document.body) => {
  const scope = within(root);
  return {
    bg: scope.queryByTestId('campaign-bg'),
    image: scope.queryByTestId('campaign-bg-image'),
    overlay: scope.queryByTestId('campaign-bg-overlay'),
  };
};

describe('CampaignBackground', () => {
  it('renders nothing without an image', () => {
    const { container } = render(<CampaignBackground imageUrl={null} mode={1} overlay={2} />);
    expect(container).toBeEmptyDOMElement();
  });

  it.each([
    [1, ['bg-cover', 'bg-center', 'bg-no-repeat'], ['campaign-bg-fixed', 'bg-repeat']],
    [2, ['bg-auto', 'bg-repeat', 'bg-top-left'], ['bg-cover', 'campaign-bg-fixed']],
    [3, ['bg-cover', 'bg-center', 'bg-no-repeat', 'campaign-bg-fixed'], ['bg-repeat']],
  ])('mode %i → image layer classes', (mode, present, absent) => {
    render(<CampaignBackground imageUrl={BG_URL} mode={mode} overlay={2} />);
    const { bg, image } = layers();
    expect(bg).toHaveAttribute('aria-hidden', 'true');
    expect(bg).toHaveClass('pointer-events-none', 'absolute', 'inset-0', '-z-10', 'overflow-hidden');
    expect(image).toHaveClass(...present);
    for (const cls of absent) expect(image).not.toHaveClass(cls);
    expect(image?.style.backgroundImage).toContain(BG_URL);
  });

  it('"Fixa ao rolar" renders as "Cobrir" where fixed is not allowed (preview, widget)', () => {
    render(<CampaignBackground imageUrl={BG_URL} mode={3} overlay={2} allowFixed={false} />);
    const { bg, image } = layers();
    expect(bg).toHaveAttribute('data-bg-mode', '1');
    expect(image).toHaveClass('bg-cover');
    expect(image).not.toHaveClass('campaign-bg-fixed');
  });

  it.each([
    [1, 'opacity-(--overlay-light)'],
    [2, 'opacity-(--overlay-medium)'],
    [3, 'opacity-(--overlay-strong)'],
  ])('layer %i → bg-background with %s', (overlay, opacityClass) => {
    render(<CampaignBackground imageUrl={BG_URL} mode={1} overlay={overlay} />);
    expect(layers().overlay).toHaveClass('absolute', 'inset-0', 'bg-background', opacityClass);
  });

  it('layer "Nenhuma" renders no overlay; unknown values fall back to Cobrir / Média', () => {
    const { unmount } = render(<CampaignBackground imageUrl={BG_URL} mode={1} overlay={0} />);
    expect(layers().overlay).toBeNull();
    unmount();

    render(<CampaignBackground imageUrl={BG_URL} mode={9} overlay={null} />);
    expect(layers().bg).toHaveAttribute('data-bg-mode', '1');
    expect(layers().overlay).toHaveClass('opacity-(--overlay-medium)');
  });

  it('quotes and escapes the url', () => {
    expect(cssImageUrl('https://x.example/a"b\\c.png')).toBe('url("https://x.example/a\\"b\\\\c.png")');
  });
});

const appearance = (overrides: Partial<BuilderAppearanceValues> = {}): BuilderAppearanceValues => ({
  ...DEFAULT_APPEARANCE,
  ...overrides,
});

describe('AppearanceStep background options', () => {
  it('hides the mode and layer options without a background', () => {
    render(<AppearanceStep values={appearance()} onChange={vi.fn()} />);
    expect(screen.getByLabelText('campaignBuilder.appearance.background')).toHaveAttribute('type', 'file');
    expect(screen.queryByTestId('bg-options')).not.toBeInTheDocument();
    expect(screen.queryByRole('radio')).not.toBeInTheDocument();
    expect(screen.queryByText('campaignBuilder.appearance.bgColorUnderImage')).not.toBeInTheDocument();
  });

  it('with a background: 3 modes, 4 layers (defaults checked) and the background color hint', () => {
    render(
      <AppearanceStep values={appearance({ bgImage: { key: BG_KEY, url: BG_URL } })} onChange={vi.fn()} />,
    );
    const modes = within(screen.getByRole('group', { name: 'campaignBuilder.appearance.bgModeLegend' })).getAllByRole('radio');
    const overlays = within(screen.getByRole('group', { name: 'campaignBuilder.appearance.bgOverlayLegend' })).getAllByRole('radio');
    expect(modes).toHaveLength(3);
    expect(overlays).toHaveLength(4);
    expect(screen.getByRole('radio', { name: /campaignBuilder\.appearance\.bgMode\.cover\b/ })).toBeChecked();
    expect(screen.getByRole('radio', { name: 'campaignBuilder.appearance.bgOverlay.medium' })).toBeChecked();
    expect(screen.getByText('campaignBuilder.appearance.bgNote')).toBeInTheDocument();
    expect(screen.getByText('campaignBuilder.appearance.bgColorUnderImage')).toBeInTheDocument();
    // The layer samples show the image with each opacity; "Nenhuma" has no layer.
    expect(screen.getByTestId('bg-overlay-sample-strong').querySelector('.opacity-\\(--overlay-strong\\)')).not.toBeNull();
    expect(screen.getByTestId('bg-overlay-sample-none').querySelectorAll('span')).toHaveLength(1);
  });

  it('changing the mode and the layer updates the form', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<AppearanceStep values={appearance({ bgImage: { key: BG_KEY, url: BG_URL } })} onChange={onChange} />);

    await user.click(screen.getByRole('radio', { name: /campaignBuilder\.appearance\.bgMode\.tile\b/ }));
    expect(onChange).toHaveBeenCalledWith('bgImageMode', 2);
    await user.click(screen.getByRole('radio', { name: 'campaignBuilder.appearance.bgOverlay.strong' }));
    expect(onChange).toHaveBeenCalledWith('bgOverlay', 3);
  });

  it('there is no image URL field', () => {
    const { container } = render(
      <AppearanceStep values={appearance({ bgImage: { key: BG_KEY, url: BG_URL } })} onChange={vi.fn()} />,
    );
    expect(container.querySelectorAll('input[type="url"]')).toHaveLength(0);
  });
});

const builderForm = (overrides: Partial<BuilderAppearanceValues>): CampaignBuilderFormState => ({
  basic: { ...DEFAULT_BASIC, title: 'Café' },
  login: DEFAULT_LOGIN,
  appearance: appearance(overrides),
  settings: DEFAULT_SETTINGS,
  entryItems: [],
  prizeItems: [],
});

const publicCampaign = (overrides: Partial<CampaignInfo> = {}): CampaignInfo => ({
  campaignId: 1, userId: null as unknown as number, title: 'Café', description: '', startTime: null, endTime: null,
  status: 2, nameRequired: true, emailRequired: true, phoneRequired: false, minAge: null, bgImage: '', topImage: '',
  youtubeUrl: '', customCss: '', minEntry: null, slug: 'cafe', timezone: null, maxEntriesPerUser: null, winnerCount: 1,
  isPublished: true, password: null, themePrimaryColor: null, themeSecondaryColor: null, themeBgColor: null,
  themeFont: null, logoImage: null, termsUrl: null, redirectUrl: null, welcomeEmailEnabled: false,
  welcomeEmailSubject: null, welcomeEmailBody: null, geoCountries: null, blockVpn: false,
  requireEmailVerification: false, entryType: 1, totalEntries: 0, totalParticipants: 0, viewCount: 0,
  gaTrackingId: null, fbPixelId: null, tiktokPixelId: null, gtmId: null, brandId: null, language: null,
  logoImageUrl: null, topImageUrl: null, bgImageUrl: null, bgImageMode: 1, bgOverlay: 2,
  ...overrides,
});

/** One entry action, so the "Tarefas" section is rendered for a visitor. */
const visitPage: EntryMethodData = {
  entryMethodId: 10, title: 'Visite o site', description: null, points: 1, entryType: 1, icon: null,
  url: 'https://example.com', daily: false, mandatory: false, unlockAfterPoints: 0, sortOrder: 0,
};

const renderPublicPage = async (campaign: CampaignInfo) => {
  vi.spyOn(publicService, 'getCampaignDetails').mockResolvedValue({ campaign, prizes: [], entryMethods: [visitPage] });
  vi.spyOn(publicService, 'getLeaderboard').mockResolvedValue([]);
  vi.spyOn(publicService, 'trackView').mockResolvedValue({ sucesso: true, mensagem: null });
  const result = render(
    <MemoryRouter initialEntries={['/c/cafe']}>
      <Routes>
        <Route path="/c/:slug" element={<PublicCampaignPage />} />
      </Routes>
    </MemoryRouter>,
  );
  await screen.findByRole('heading', { level: 1, name: campaign.title });
  return result;
};

describe('background on the public page and in the preview', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    localStorage.clear();
  });

  it('preview equals the page (same image and layer); "Fixa ao rolar" is fixed only on the page', async () => {
    // Preview: from the form.
    const model = buildPreviewModel(builderForm({ bgImage: { key: BG_KEY, url: BG_URL }, bgImageMode: 3, bgOverlay: 3 }));
    const { unmount } = render(<CampaignPreview model={model} variant="panel" />);
    const preview = layers(screen.getByTestId('campaign-preview-content'));
    expect(preview.image?.style.backgroundImage).toContain(BG_URL);
    expect(preview.image).toHaveClass('bg-cover');
    expect(preview.image).not.toHaveClass('campaign-bg-fixed');
    expect(preview.overlay).toHaveClass('opacity-(--overlay-strong)');
    expect(screen.getByText('campaignBuilder.preview.fixedNote')).toBeInTheDocument();
    unmount();

    // Page: the same campaign as saved.
    await renderPublicPage(publicCampaign({ bgImage: BG_KEY, bgImageUrl: BG_URL, bgImageMode: 3, bgOverlay: 3 }));
    const page = layers();
    expect(page.image?.style.backgroundImage).toBe(preview.image?.style.backgroundImage);
    expect(page.image).toHaveClass('bg-cover', 'campaign-bg-fixed');
    expect(page.overlay).toHaveClass('opacity-(--overlay-strong)');
    // The root keeps its background color under the image, as a stacking context.
    expect(page.bg?.parentElement).toHaveClass('relative', 'isolate', 'bg-background');
  });

  it('with a background, header, footer and sections sit on solid surfaces', async () => {
    // Feature 017: the footer ("Feito com Viralt") only exists on plans that show the badge.
    await renderPublicPage(publicCampaign({
      bgImage: BG_KEY, bgImageUrl: BG_URL, bgImageMode: 2, bgOverlay: 0, showViraltBadge: true,
    }));
    expect(layers().image).toHaveClass('bg-repeat');
    expect(layers().overlay).toBeNull();
    expect(screen.getByRole('banner')).toHaveClass('bg-surface', 'border-b');
    expect(screen.getByRole('contentinfo')).toHaveClass('bg-surface');
    const tasks = screen.getByRole('heading', { name: 'public.actions_title' }).closest('section');
    expect(tasks).toHaveClass('bg-surface', 'rounded-xl', 'border', 'shadow-md');
  });

  it('without a background nothing changes (no layer, header straight on the page color)', async () => {
    await renderPublicPage(publicCampaign());
    expect(layers().bg).toBeNull();
    expect(screen.getByRole('banner')).not.toHaveClass('bg-surface');
  });

  it('a legacy background link (no bgImageUrl) is still shown', async () => {
    await renderPublicPage(publicCampaign({ bgImage: 'https://old.example/bg.jpg', bgImageUrl: null }));
    expect(layers().image?.style.backgroundImage).toContain('https://old.example/bg.jpg');
  });
});
