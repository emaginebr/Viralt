// T010 (feature 020, US1): writers end a campaign from its page (/campaigns/:id) with an inline
// confirmation (no modal): "Encerrar campanha" → block [data-testid=end-campaign-confirm] with
// "Encerrar" / "Voltar"; on success the status badge shows "Encerrada".
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import CampaignDetailPage from '../Pages/CampaignDetailPage';
import type { CampaignInfo } from '../types/campaign';

// react-i18next: real pt texts (nested keys, {{x}} interpolation).
vi.mock('react-i18next', async () => {
  const translations = (await import('../../public/locales/pt/translation.json')).default as Record<string, unknown>;
  const lookup = (key: string): string | undefined => {
    const value = key.split('.').reduce<unknown>(
      (node, part) => (node && typeof node === 'object' ? (node as Record<string, unknown>)[part] : undefined),
      translations,
    );
    return typeof value === 'string' ? value : undefined;
  };
  const t = (key: string, options?: Record<string, unknown>): string => {
    const template = lookup(key) ?? (typeof options?.defaultValue === 'string' ? options.defaultValue : key);
    return template.replace(/\{\{(\w+)\}\}/g, (match: string, name: string) =>
      (options && name in options ? String(options[name]) : match));
  };
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
    Trans: ({ i18nKey }: { i18nKey: string }) => t(i18nKey),
  };
});

const fixtures = vi.hoisted(() => {
  const ok = { sucesso: true, mensagem: null as string | null, erros: null as string[] | null };
  return {
    ok,
    current: { campaign: null as unknown as CampaignInfo },
    getCampaignFull: vi.fn(),
    getCampaignById: vi.fn(),
    endCampaign: vi.fn(),
    listEntryMethods: vi.fn(async () => ({ ...ok, entryMethods: [] })),
    listPrizes: vi.fn(async () => ({ ...ok, prizes: [] })),
    getPrizeById: vi.fn(),
    toastSuccess: vi.fn(),
  };
});

vi.mock('sonner', () => ({ toast: { success: fixtures.toastSuccess, error: vi.fn() } }));
vi.mock('../hooks/useCampaign', () => {
  const hook = {
    getCampaignFull: fixtures.getCampaignFull,
    getCampaignById: fixtures.getCampaignById,
    endCampaign: fixtures.endCampaign,
  };
  return { useCampaign: () => hook };
});
vi.mock('../hooks/useCampaignEntry', () => {
  const hook = { listEntryMethods: fixtures.listEntryMethods };
  return { useCampaignEntry: () => hook };
});
vi.mock('../hooks/usePrize', () => {
  const hook = { listByCampaign: fixtures.listPrizes, getPrizeById: fixtures.getPrizeById };
  return { usePrize: () => hook };
});
vi.mock('../hooks/useBrand', async () => {
  const { createBrandHookMock } = await import('./brandHookMock');
  const brand = createBrandHookMock();
  return { useBrand: () => brand, default: () => brand };
});
vi.mock('../Services/analyticsService', () => ({
  analyticsService: {
    getCampaignAnalytics: vi.fn(async () => ({
      totalParticipants: 0, totalEntries: 0, totalViews: 0, conversionRate: 0, referralCount: 0,
    })),
    getCampaignPerformance: vi.fn(() => new Promise(() => undefined)),
  },
}));

const baseCampaign: CampaignInfo = {
  campaignId: 12, userId: 3, title: 'Sorteio de verão', description: 'Descrição',
  startTime: '2027-01-10T12:00', endTime: '2027-01-20T12:00', status: 2,
  nameRequired: true, emailRequired: true, phoneRequired: false, minAge: null,
  bgImage: '', topImage: '', youtubeUrl: '', customCss: '', minEntry: null, slug: 'verao',
  timezone: 'America/Sao_Paulo', maxEntriesPerUser: null, winnerCount: 1, isPublished: true,
  password: null, themePrimaryColor: '#123456', themeSecondaryColor: null, themeBgColor: null,
  themeFont: null, logoImage: null, termsUrl: null, redirectUrl: null, welcomeEmailEnabled: false,
  welcomeEmailSubject: null, welcomeEmailBody: null, geoCountries: null, blockVpn: false,
  requireEmailVerification: false, entryType: 1, totalEntries: 0, totalParticipants: 0, viewCount: 0,
  gaTrackingId: null, fbPixelId: null, tiktokPixelId: null, gtmId: null, brandId: 5, language: 'pt',
  bgImageMode: 1, bgOverlay: 2, brand: { brandId: 5, name: 'Marca', logoImageUrl: null },
};

const setup = (overrides: Partial<CampaignInfo> = {}) => {
  const campaign = { ...baseCampaign, ...overrides };
  fixtures.current.campaign = campaign;
  fixtures.getCampaignFull.mockImplementation(async () => ({ ...fixtures.ok, campaign: fixtures.current.campaign }));
  fixtures.getCampaignById.mockImplementation(async () => ({
    ...fixtures.ok, campaign: fixtures.current.campaign, entryMethods: [],
  }));
  return render(
    <MemoryRouter initialEntries={['/campaigns/12']}>
      <Routes>
        <Route path="/campaigns/:campaignId" element={<CampaignDetailPage />} />
      </Routes>
    </MemoryRouter>,
  );
};

const waitForPage = () => screen.findByRole('heading', { level: 1, name: 'Sorteio de verão' });

beforeEach(() => {
  vi.stubGlobal('fetch', vi.fn());
  fixtures.endCampaign.mockReset();
  fixtures.toastSuccess.mockReset();
});

afterEach(() => {
  vi.unstubAllGlobals();
});

describe('CampaignDetailPage — end campaign (feature 020)', () => {
  it('shows "Encerrar campanha" to a writer of an active campaign', async () => {
    setup({ access: { role: 'writer', canWrite: true, canViewPersonalData: true } });
    await waitForPage();
    expect(screen.getByRole('button', { name: 'Encerrar campanha' })).toBeInTheDocument();
    expect(screen.queryByTestId('end-campaign-confirm')).not.toBeInTheDocument();
  });

  it('hides the button when the campaign is already ended (status 3)', async () => {
    setup({ status: 3 });
    await waitForPage();
    expect(screen.getByText('Encerrada')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Encerrar campanha' })).not.toBeInTheDocument();
  });

  it('hides the button when the campaign is archived (status 5)', async () => {
    setup({ status: 5 });
    await waitForPage();
    expect(screen.queryByRole('button', { name: 'Encerrar campanha' })).not.toBeInTheDocument();
  });

  it('hides the button for readers', async () => {
    setup({
      access: { role: 'reader', canWrite: false, canViewPersonalData: false },
      owner: { userId: 9, name: 'Dona' },
    });
    await waitForPage();
    expect(screen.queryByRole('button', { name: 'Encerrar campanha' })).not.toBeInTheDocument();
  });

  it('confirms inline, calls endCampaign and the badge shows "Encerrada"', async () => {
    const user = userEvent.setup();
    fixtures.endCampaign.mockImplementation(async () => ({
      ...fixtures.ok, campaign: { ...fixtures.current.campaign, status: 3 },
    }));
    setup();
    await waitForPage();
    expect(screen.queryByText('Encerrada')).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Encerrar campanha' }));
    const block = screen.getByTestId('end-campaign-confirm');
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(within(block).getByText(/deixa de aceitar participantes/)).toBeInTheDocument();

    await user.click(within(block).getByRole('button', { name: 'Encerrar' }));
    expect(fixtures.endCampaign).toHaveBeenCalledWith(12);
    expect(await screen.findByText('Encerrada')).toBeInTheDocument();
    expect(screen.queryByTestId('end-campaign-confirm')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Encerrar campanha' })).not.toBeInTheDocument();
    expect(fixtures.toastSuccess).toHaveBeenCalledWith('Campanha encerrada.');
  });

  it('"Voltar" closes the confirmation without ending the campaign', async () => {
    const user = userEvent.setup();
    setup();
    await waitForPage();
    await user.click(screen.getByRole('button', { name: 'Encerrar campanha' }));
    const block = screen.getByTestId('end-campaign-confirm');
    await user.click(within(block).getByRole('button', { name: 'Voltar' }));
    expect(screen.queryByTestId('end-campaign-confirm')).not.toBeInTheDocument();
    expect(fixtures.endCampaign).not.toHaveBeenCalled();
    expect(screen.getByRole('button', { name: 'Encerrar campanha' })).toHaveFocus();
  });

  it('shows the API message in an alert when ending fails', async () => {
    const user = userEvent.setup();
    fixtures.endCampaign.mockImplementation(async () => {
      throw new Error('Campanha arquivada não pode ser encerrada.');
    });
    setup();
    await waitForPage();
    await user.click(screen.getByRole('button', { name: 'Encerrar campanha' }));
    const block = screen.getByTestId('end-campaign-confirm');
    await user.click(within(block).getByRole('button', { name: 'Encerrar' }));
    expect(await within(block).findByRole('alert')).toHaveTextContent('Campanha arquivada não pode ser encerrada.');
    expect(screen.queryByText('Encerrada')).not.toBeInTheDocument();
  });
});
