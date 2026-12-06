// T046 (feature 007, US3): editable cover — upload field in Aparência, cover in the preview and on
// the page (by `topImageUrl`), thumbnail in the review and `og:image` filled.
import { render, screen, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import CampaignPreview from '../Components/CampaignPreview';
import AppearanceStep from '../Pages/CampaignBuilderPage/steps/AppearanceStep';
import ReviewStep from '../Pages/CampaignBuilderPage/steps/ReviewStep';
import PublicCampaignPage from '../Pages/PublicCampaignPage';
import { DEFAULT_APPEARANCE, DEFAULT_BASIC, DEFAULT_LOGIN, DEFAULT_SETTINGS } from '../Pages/CampaignBuilderPage/formState';
import { buildPreviewModel } from '../Services/campaignPreviewModel';
import { publicService } from '../Services/publicService';
import type { CampaignInfo } from '../types/campaign';
import type { CampaignBuilderFormState } from '../types/campaignBuilder';
import type { ImageValue } from '../types/image';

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

const COVER_KEY = 'campaigns/7/0123456789abcdef0123456789abcdef.jpg';
const COVER_URL = 'https://cdn.example/viralt/campaigns/7/0123456789abcdef0123456789abcdef.jpg';

const form = (topImage: ImageValue | null): CampaignBuilderFormState => ({
  basic: { ...DEFAULT_BASIC, title: 'Café' },
  login: DEFAULT_LOGIN,
  appearance: { ...DEFAULT_APPEARANCE, topImage },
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

const renderPublicPage = async (campaign: CampaignInfo) => {
  vi.spyOn(publicService, 'getCampaignDetails').mockResolvedValue({ campaign, prizes: [], entryMethods: [] });
  vi.spyOn(publicService, 'getLeaderboard').mockResolvedValue([]);
  vi.spyOn(publicService, 'trackView').mockResolvedValue({ sucesso: true, mensagem: null });
  render(
    <MemoryRouter initialEntries={['/c/cafe']}>
      <Routes>
        <Route path="/c/:slug" element={<PublicCampaignPage />} />
      </Routes>
    </MemoryRouter>,
  );
  await screen.findByRole('heading', { level: 1, name: campaign.title });
};

const heroImageSrc = (root: HTMLElement): string | null => {
  const heading = within(root).getByRole('heading', { level: 1, hidden: true });
  // The cover is the full-bleed `object-cover` image of the hero (the brand mark is another img).
  return heading.closest('section')?.querySelector('img.object-cover')?.getAttribute('src') ?? null;
};

const ogImage = (): string | null =>
  document.head.querySelector('meta[property="og:image"]')?.getAttribute('content') ?? null;

describe('campaign cover', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    document.head.querySelector('meta[property="og:image"]')?.remove();
  });

  it('Aparência: the cover is a file upload (no URL field)', () => {
    const { container } = render(<AppearanceStep values={{ ...DEFAULT_APPEARANCE }} onChange={vi.fn()} />);
    expect(screen.getByLabelText('campaignBuilder.appearance.cover')).toHaveAttribute('type', 'file');
    expect(screen.getByText('campaignBuilder.appearance.coverHint')).toBeInTheDocument();
    expect(container.querySelectorAll('input[type="url"]')).toHaveLength(0);
  });

  it('the preview shows the cover uploaded in the form at the top', () => {
    render(<CampaignPreview model={buildPreviewModel(form({ key: COVER_KEY, url: COVER_URL }))} variant="panel" />);
    expect(heroImageSrc(screen.getByTestId('campaign-preview-content'))).toBe(COVER_URL);
  });

  it('the preview has no cover image without one', () => {
    render(<CampaignPreview model={buildPreviewModel(form(null))} variant="panel" />);
    expect(heroImageSrc(screen.getByTestId('campaign-preview-content'))).toBeNull();
  });

  it('the review shows a cover thumbnail', () => {
    render(<ReviewStep form={form({ key: COVER_KEY, url: COVER_URL })} pendings={[]} onEdit={vi.fn()} />);
    const thumbs = screen.getAllByRole('img', { name: 'imageUpload.thumbAlt' });
    expect(thumbs.map((img) => img.getAttribute('src'))).toContain(COVER_URL);
  });

  it('the public page shows the cover by topImageUrl and fills og:image', async () => {
    await renderPublicPage(publicCampaign({ topImage: COVER_KEY, topImageUrl: COVER_URL }));
    expect(heroImageSrc(document.body)).toBe(COVER_URL);
    expect(ogImage()).toBe(COVER_URL);
  });

  it('a legacy cover link (no topImageUrl) is still shown and used as og:image', async () => {
    await renderPublicPage(publicCampaign({ topImage: 'https://old.example/top.png', topImageUrl: null }));
    expect(heroImageSrc(document.body)).toBe('https://old.example/top.png');
    expect(ogImage()).toBe('https://old.example/top.png');
  });

  it('a bare key without URL is never used (no cover, no og:image)', async () => {
    await renderPublicPage(publicCampaign({ topImage: COVER_KEY, topImageUrl: null }));
    expect(heroImageSrc(document.body)).toBeNull();
    expect(ogImage()).toBeNull();
  });
});
