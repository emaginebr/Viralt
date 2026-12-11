// T030 (feature 015, US4): the campaign logo is always the brand logo (research R7). The API sends
// `logoImage: null` and `logoImageUrl` = brand logo; the public page uses only `logoImageUrl` and,
// without it, shows no logo (initial + "por {marca}").
import { render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import PublicCampaignPage from '../Pages/PublicCampaignPage';
import { publicService } from '../Services/publicService';
import { campaignLogoSrc } from '../Services/imageUrl';
import type { CampaignInfo } from '../types/campaign';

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

const BRAND_LOGO = 'https://cdn.example/viralt/brands/1/logo.png';

const publicCampaign = (overrides: Partial<CampaignInfo> = {}): CampaignInfo => ({
  campaignId: 1, userId: 0, title: 'Café', description: '', startTime: null, endTime: null,
  status: 2, nameRequired: true, emailRequired: true, phoneRequired: false, minAge: null, bgImage: '', topImage: '',
  youtubeUrl: '', customCss: '', minEntry: null, slug: 'cafe', timezone: null, maxEntriesPerUser: null, winnerCount: 1,
  isPublished: true, password: null, themePrimaryColor: null, themeSecondaryColor: null, themeBgColor: null,
  themeFont: null, termsUrl: null, redirectUrl: null, welcomeEmailEnabled: false,
  welcomeEmailSubject: null, welcomeEmailBody: null, geoCountries: null, blockVpn: false,
  requireEmailVerification: false, entryType: 1, totalEntries: 0, totalParticipants: 0, viewCount: 0,
  gaTrackingId: null, fbPixelId: null, tiktokPixelId: null, gtmId: null, brandId: 1, language: null,
  logoImageUrl: BRAND_LOGO, topImageUrl: null, bgImageUrl: null, bgImageMode: 1, bgOverlay: 2,
  brand: { brandId: 1, name: 'Pontua', logoImageUrl: BRAND_LOGO },
  ...overrides,
});

const renderPublicPage = async (campaign: CampaignInfo) => {
  vi.spyOn(publicService, 'getCampaignDetails').mockResolvedValue({ campaign, prizes: [], entryMethods: [] });
  vi.spyOn(publicService, 'getLeaderboard').mockResolvedValue([]);
  vi.spyOn(publicService, 'trackView').mockResolvedValue({ sucesso: true, mensagem: null });
  const view = render(
    <MemoryRouter initialEntries={['/c/cafe']}>
      <Routes>
        <Route path="/c/:slug" element={<PublicCampaignPage />} />
      </Routes>
    </MemoryRouter>,
  );
  await screen.findByRole('heading', { level: 1, name: campaign.title });
  return view;
};

/** Sources of the images of the public header (the logo is the only campaign image there). */
const headerImageSources = (container: HTMLElement): (string | null)[] =>
  Array.from(container.querySelectorAll('header img')).map((img) => img.getAttribute('src'));

describe('campaign logo = brand logo (feature 015)', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('campaignLogoSrc reads only logoImageUrl, never the legacy logoImage', () => {
    expect(campaignLogoSrc({ logoImageUrl: BRAND_LOGO })).toBe(BRAND_LOGO);
    expect(campaignLogoSrc({ logoImageUrl: '  ' })).toBeNull();
    expect(campaignLogoSrc(null)).toBeNull();
    // A legacy link left in `logoImage` is ignored.
    const legacy: { logoImageUrl: string | null; logoImage: string } = {
      logoImageUrl: null,
      logoImage: 'https://old.example/logo.png',
    };
    expect(campaignLogoSrc(legacy)).toBeNull();
  });

  it('the public page shows the brand logo in the header', async () => {
    const { container } = await renderPublicPage(publicCampaign());
    expect(headerImageSources(container)).toContain(BRAND_LOGO);
  });

  it('a brand without logo: no logo image, the initial and "por {marca}"', async () => {
    const { container } = await renderPublicPage(publicCampaign({
      logoImageUrl: null,
      // Even if an old payload still carried the legacy link, it is not used.
      logoImage: 'https://old.example/logo.png',
      brand: { brandId: 1, name: 'Pontua', logoImageUrl: null },
    }));

    expect(headerImageSources(container)).not.toContain('https://old.example/logo.png');
    expect(headerImageSources(container)).not.toContain(BRAND_LOGO);
    const header = container.querySelector('header') as HTMLElement;
    expect(header).toHaveTextContent('C');
    expect(header).toHaveTextContent('public.brand.by');
  });
});
