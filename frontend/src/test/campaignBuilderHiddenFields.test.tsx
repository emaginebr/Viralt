// Edit mode of the campaign builder must not erase the fields GraphQL hides: campaign `password`,
// `geoCountries`, `welcomeEmailSubject`, `welcomeEmailBody` and prize `couponCode`. They are read
// through REST (`api/Campaign/get/{id}`, `api/Prize/get/{id}`) and sent back unchanged on save.
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import CampaignBuilderPage from '../Pages/CampaignBuilderPage';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import { campaignService } from '../Services/campaignService';
import { prizeService } from '../Services/prizeService';
import type { CampaignInfo, CampaignUpdateInfo } from '../types/campaign';
import type { EntryMethod } from '../types/campaignEntry';
import type { PrizeInfo, PrizeUpdateInfo } from '../types/prize';

// react-i18next: t() returns the key (stable function, so the load effect runs once).
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const CAMPAIGN_ID = 7;
const PRIZE_ID = 11;

const fullCampaign = (): CampaignInfo => ({
  campaignId: CAMPAIGN_ID,
  userId: 42,
  title: 'Sorteio de verão',
  description: 'Concorra a um café',
  startTime: null,
  endTime: null,
  status: 2,
  nameRequired: true,
  emailRequired: true,
  phoneRequired: false,
  minAge: null,
  bgImage: '',
  topImage: '',
  youtubeUrl: '',
  customCss: '',
  minEntry: null,
  slug: 'sorteio-de-verao',
  timezone: 'America/Sao_Paulo',
  maxEntriesPerUser: null,
  winnerCount: 1,
  isPublished: true,
  password: 'segredo123',
  themePrimaryColor: '#ff4f9a',
  themeSecondaryColor: '#10b981',
  themeBgColor: null,
  themeFont: null,
  logoImage: null,
  termsUrl: null,
  redirectUrl: null,
  welcomeEmailEnabled: true,
  welcomeEmailSubject: 'Bem-vindo ao sorteio',
  welcomeEmailBody: 'Olá! Obrigado por participar.',
  geoCountries: 'BR,PT',
  blockVpn: false,
  requireEmailVerification: false,
  entryType: 1,
  totalEntries: 120,
  totalParticipants: 35,
  viewCount: 900,
  gaTrackingId: null,
  fbPixelId: null,
  tiktokPixelId: null,
  gtmId: null,
  brandId: 1,
  language: 'pt',
  bgImageMode: 1,
  bgOverlay: 2,
  // Feature 014: published campaign, brand fixed.
  brand: { brandId: 1, name: 'Pontua', logoImageUrl: null },
  canChangeBrand: false,
});

const savedEntry = (): EntryMethod => ({
  entryId: 30,
  campaignId: CAMPAIGN_ID,
  entryType: ENTRY_ACTION_TYPE.VISIT_PAGE,
  title: 'Visite o site',
  entries: 1,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  sortOrder: 0,
  targetUrl: 'https://example.com',
  icon: null,
});

const fullPrize = (): PrizeInfo => ({
  prizeId: PRIZE_ID,
  campaignId: CAMPAIGN_ID,
  title: 'Café',
  description: null,
  image: null,
  quantity: 1,
  prizeType: 0,
  couponCode: 'CAFE10',
  sortOrder: 1,
  minEntriesRequired: null,
  imageUrl: null,
});

const mocks = vi.hoisted(() => ({
  campaign: {
    getCampaignById: vi.fn(),
    getCampaignFull: vi.fn(),
    insertCampaign: vi.fn(),
    updateCampaign: vi.fn(),
  },
  prize: {
    listByCampaign: vi.fn(),
    getPrizeById: vi.fn(),
    insertPrize: vi.fn(),
    updatePrize: vi.fn(),
    deletePrize: vi.fn(),
  },
  entry: {
    listEntryMethods: vi.fn(),
    insertEntryMethod: vi.fn(),
    updateEntryMethod: vi.fn(),
    reorderEntryMethods: vi.fn(),
    deleteEntryMethod: vi.fn(),
  },
}));

vi.mock('../hooks/useCampaign', () => ({ useCampaign: () => mocks.campaign }));
vi.mock('../hooks/usePrize', () => ({ usePrize: () => mocks.prize }));
vi.mock('../hooks/useCampaignEntry', () => ({ useCampaignEntry: () => mocks.entry }));
// Organizer with a confirmed e-mail (editing is never blocked anyway).
vi.mock('../hooks/useAuth', () => {
  const auth = {
    isAuthenticated: true,
    emailConfirmed: true,
    user: { userId: 1, name: 'Ana', email: 'ana@example.com', emailConfirmed: true },
    resendConfirmation: vi.fn(),
    loadProfile: vi.fn(async () => ({ sucesso: true, mensagem: null, erros: null, status: 200 })),
  };
  return { useAuth: () => auth, default: () => auth };
});
// Feature 014: the campaign's brand (its site is the one of the saved "Visitar página" task).
vi.mock('../hooks/useBrand', async () => {
  const { createBrandHookMock, makeBrand } = await import('./brandHookMock');
  const brand = createBrandHookMock([makeBrand({ websiteUrl: 'https://example.com' })]);
  return { useBrand: () => brand, default: () => brand };
});

const STEPS = ['basic', 'entries', 'prizes', 'login', 'appearance', 'settings', 'review'];

const stepOf = (tab: HTMLElement): string | undefined =>
  STEPS.find((id) => tab.textContent?.includes(`campaignBuilder.steps.${id}`));

const selectedStep = (): string | undefined =>
  stepOf(screen.getAllByRole('tab').find((tab) => tab.getAttribute('aria-selected') === 'true')!);

const goToReview = async (user: ReturnType<typeof userEvent.setup>) => {
  while (selectedStep() !== 'review') {
    await user.click(screen.getByRole('button', { name: 'campaignBuilder.nextStep' }));
  }
};

const renderEditBuilder = () =>
  render(
    <MemoryRouter initialEntries={[`/campaigns/${CAMPAIGN_ID}/edit`]}>
      <ConfirmProvider>
        <Routes>
          <Route path="/campaigns/:campaignId/edit" element={<CampaignBuilderPage />} />
          <Route path="/campaigns" element={<p>campaigns list</p>} />
        </Routes>
      </ConfirmProvider>
    </MemoryRouter>,
  );

describe('CampaignBuilderPage edit: fields hidden by GraphQL', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mocks.campaign.getCampaignFull.mockResolvedValue({ sucesso: true, mensagem: null, erros: null, campaign: fullCampaign() });
    // GraphQL is only the fallback of the task list: never needed here.
    mocks.campaign.getCampaignById.mockResolvedValue({ sucesso: true, mensagem: null, erros: null, campaign: null, entryMethods: [] });
    mocks.campaign.updateCampaign.mockImplementation(async (data: CampaignUpdateInfo) => ({
      sucesso: true, mensagem: null, erros: null, campaign: { ...fullCampaign(), ...data },
    }));
    mocks.entry.listEntryMethods.mockResolvedValue({ sucesso: true, mensagem: null, erros: null, entryMethods: [savedEntry()] });
    mocks.entry.updateEntryMethod.mockResolvedValue({ sucesso: true, mensagem: null, erros: null, entryMethod: savedEntry() });
    mocks.entry.reorderEntryMethods.mockResolvedValue({ sucesso: true, mensagem: null });
    // The GraphQL list has no couponCode.
    mocks.prize.listByCampaign.mockResolvedValue({
      sucesso: true, mensagem: '', erros: null, prizes: [{ ...fullPrize(), couponCode: null }],
    });
    mocks.prize.getPrizeById.mockResolvedValue({ sucesso: true, mensagem: '', erros: null, prize: fullPrize() });
    mocks.prize.updatePrize.mockImplementation(async (data: PrizeUpdateInfo) => ({
      sucesso: true, mensagem: '', erros: null, prize: { ...fullPrize(), ...data },
    }));
  });

  it('saving without touching anything keeps password, countries, welcome e-mail and the coupon code', async () => {
    const user = userEvent.setup();
    renderEditBuilder();

    await waitFor(() => expect(screen.getByDisplayValue('Sorteio de verão')).toBeInTheDocument());
    expect(mocks.campaign.getCampaignFull).toHaveBeenCalledWith(CAMPAIGN_ID);
    expect(mocks.prize.getPrizeById).toHaveBeenCalledWith(PRIZE_ID);

    await goToReview(user);
    const update = screen.getByRole('button', { name: 'campaignBuilder.update' });
    await waitFor(() => expect(update).toBeEnabled());
    await user.click(update);
    await user.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'campaignBuilder.update' }));

    await waitFor(() => expect(mocks.prize.updatePrize).toHaveBeenCalledTimes(1));

    // Already published: a single campaign update, with the hidden fields as loaded.
    expect(mocks.campaign.updateCampaign).toHaveBeenCalledTimes(1);
    const sent = mocks.campaign.updateCampaign.mock.calls[0][0] as CampaignUpdateInfo;
    expect(sent).toMatchObject({
      campaignId: CAMPAIGN_ID,
      userId: 42,
      password: 'segredo123',
      geoCountries: 'BR,PT',
      welcomeEmailEnabled: true,
      welcomeEmailSubject: 'Bem-vindo ao sorteio',
      welcomeEmailBody: 'Olá! Obrigado por participar.',
      slug: 'sorteio-de-verao',
      isPublished: true,
      // Feature 014: the brand goes back unchanged.
      brandId: 1,
      totalEntries: 120,
      totalParticipants: 35,
      viewCount: 900,
    });
    // Feature 015 (R7): the logo is the brand logo; the builder never sends `logoImage`.
    expect(sent).not.toHaveProperty('logoImage');

    const sentPrize = mocks.prize.updatePrize.mock.calls[0][0] as PrizeUpdateInfo;
    expect(sentPrize).toMatchObject({ prizeId: PRIZE_ID, campaignId: CAMPAIGN_ID, couponCode: 'CAFE10' });
    expect(mocks.prize.insertPrize).not.toHaveBeenCalled();
    expect(mocks.prize.deletePrize).not.toHaveBeenCalled();
  }, 15000);

  it('blocks saving while the campaign is still loading (a half-loaded form would erase data)', async () => {
    mocks.campaign.getCampaignFull.mockReturnValue(new Promise<never>(() => undefined));
    const user = userEvent.setup();
    renderEditBuilder();

    await goToReview(user);
    expect(screen.getByRole('button', { name: 'campaignBuilder.update' })).toBeDisabled();
    expect(mocks.campaign.updateCampaign).not.toHaveBeenCalled();
  }, 15000);

  it('blocks saving and shows the load error when a prize cannot be read in full', async () => {
    mocks.prize.getPrizeById.mockRejectedValue(new Error('Not found'));
    const user = userEvent.setup();
    renderEditBuilder();

    await waitFor(() => expect(screen.getByText('campaignBuilder.loadFailed')).toBeInTheDocument());
    await goToReview(user);
    expect(screen.getByRole('button', { name: 'campaignBuilder.update' })).toBeDisabled();
  }, 15000);
});

const jsonResponse = (payload: unknown, status = 200): Response =>
  ({
    ok: status >= 200 && status < 300,
    status,
    statusText: status === 200 ? 'OK' : 'Not Found',
    headers: new Headers({ 'Content-Type': 'application/json' }),
    json: async () => payload,
    text: async () => JSON.stringify(payload),
  }) as unknown as Response;

describe('full REST reads', () => {
  let fetchMock: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  const lastCall = (): { url: string; init: RequestInit } => {
    const [url, init] = fetchMock.mock.calls[fetchMock.mock.calls.length - 1] as [string, RequestInit];
    return { url, init };
  };

  it('campaignService.getFull reads GET api/Campaign/get/{id} with the hidden fields', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ ...fullCampaign(), entryType: '1' }));

    const result = await campaignService.getFull(CAMPAIGN_ID);

    const { url, init } = lastCall();
    expect(url).toMatch(/\/api\/Campaign\/get\/7$/);
    expect(init.method).toBe('GET');
    expect(result.sucesso).toBe(true);
    expect(result.campaign).toMatchObject({
      userId: 42,
      password: 'segredo123',
      geoCountries: 'BR,PT',
      welcomeEmailSubject: 'Bem-vindo ao sorteio',
      welcomeEmailBody: 'Olá! Obrigado por participar.',
      entryType: 1,
    });
  });

  it('campaignService.getFull rejects on 404 (campaign of another owner)', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: false, mensagem: 'Campaign not found' }, 404));
    await expect(campaignService.getFull(99)).rejects.toBeDefined();
  });

  it('prizeService.getById reads GET api/Prize/get/{id} with the coupon code', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ ...fullPrize(), prizeType: '0' }));

    const result = await prizeService.getById(PRIZE_ID);

    const { url, init } = lastCall();
    expect(url).toMatch(/\/api\/Prize\/get\/11$/);
    expect(init.method).toBe('GET');
    expect(result.sucesso).toBe(true);
    expect(result.prize).toMatchObject({ prizeId: PRIZE_ID, couponCode: 'CAFE10', prizeType: 0 });
  });
});
