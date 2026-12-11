// T018 (feature 015, US2): the campaign page shows the builder preview of the saved campaign, by
// the width of the page container (docs/design/campaign-detail.md §2.1): narrow → "Ver preview"
// button in the header; medium → panel at 75 % (301 px column); wide → panel at 100 % (399 px).
// The campaign is read like the builder reads it to edit, and the preview never calls
// publicService (no track-view) nor the network.
import { act, render, screen, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import CampaignDetailPage from '../Pages/CampaignDetailPage';
import { publicService } from '../Services/publicService';
import type { CampaignInfo } from '../types/campaign';
import type { EntryMethod } from '../types/campaignEntry';
import type { PrizeInfo } from '../types/prize';

// react-i18next: t() returns the key.
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const fixtures = vi.hoisted(() => {
  const campaign: CampaignInfo = {
    campaignId: 12,
    userId: 3,
    title: 'Sorteio de verão',
    description: 'Descrição',
    startTime: '2027-01-10T12:00',
    endTime: '2027-01-20T12:00',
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
    slug: 'verao',
    timezone: 'America/Sao_Paulo',
    maxEntriesPerUser: null,
    winnerCount: 1,
    isPublished: true,
    password: null,
    themePrimaryColor: '#123456',
    themeSecondaryColor: null,
    themeBgColor: null,
    themeFont: null,
    logoImage: null,
    termsUrl: null,
    redirectUrl: null,
    welcomeEmailEnabled: false,
    welcomeEmailSubject: null,
    welcomeEmailBody: null,
    geoCountries: null,
    blockVpn: false,
    requireEmailVerification: false,
    entryType: 1,
    totalEntries: 0,
    totalParticipants: 0,
    viewCount: 0,
    gaTrackingId: null,
    fbPixelId: null,
    tiktokPixelId: null,
    gtmId: null,
    brandId: 5,
    language: 'pt',
    bgImageMode: 1,
    bgOverlay: 2,
    brand: { brandId: 5, name: 'Marca', logoImageUrl: null },
  };
  const entry: EntryMethod = {
    entryId: 40, campaignId: 12, entryType: 1, title: 'Visite o site salvo', entries: 2, daily: false, mandatory: false,
    unlockAfterPoints: 0, sortOrder: 0, targetUrl: 'https://example.com', icon: null,
  };
  const prize: PrizeInfo = {
    prizeId: 70, campaignId: 12, title: 'Fone de ouvido', description: null, image: null, quantity: 1,
    prizeType: 0, couponCode: 'SEGREDO', sortOrder: 1, minEntriesRequired: null, imageUrl: null,
  };
  const ok: { sucesso: boolean; mensagem: string | null; erros: string[] | null } = {
    sucesso: true,
    mensagem: null,
    erros: null,
  };
  return {
    campaign,
    getCampaignFull: vi.fn(async () => ({ ...ok, campaign })),
    getCampaignById: vi.fn(async () => ({ ...ok, campaign, entryMethods: [entry] })),
    listEntryMethods: vi.fn(async () => ({ ...ok, entryMethods: [entry] })),
    listPrizes: vi.fn(async () => ({ ...ok, prizes: [{ ...prize, couponCode: null }] })),
    getPrizeById: vi.fn(async () => ({ ...ok, prize })),
    getCampaignAnalytics: vi.fn(async () => ({
      totalParticipants: 0, totalEntries: 0, totalViews: 0, conversionRate: 0, referralCount: 0,
    })),
    getCampaignPerformance: vi.fn(() => new Promise(() => undefined)),
  };
});

vi.mock('../hooks/useCampaign', () => {
  const hook = { getCampaignFull: fixtures.getCampaignFull, getCampaignById: fixtures.getCampaignById };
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
    getCampaignAnalytics: fixtures.getCampaignAnalytics,
    getCampaignPerformance: fixtures.getCampaignPerformance,
  },
}));

/** ResizeObserver that the test drives (same as builderLayout.test.tsx). */
class MockResizeObserver {
  static instances: MockResizeObserver[] = [];

  readonly elements = new Set<Element>();

  private readonly callback: ResizeObserverCallback;

  constructor(callback: ResizeObserverCallback) {
    this.callback = callback;
    MockResizeObserver.instances.push(this);
  }

  observe(element: Element): void {
    this.elements.add(element);
  }

  unobserve(element: Element): void {
    this.elements.delete(element);
  }

  disconnect(): void {
    this.elements.clear();
  }

  notify(element: Element, width: number): void {
    const entry = { target: element, contentRect: { width } as DOMRectReadOnly } as ResizeObserverEntry;
    this.callback([entry], this as unknown as ResizeObserver);
  }
}

const resize = (element: Element, width: number): void => {
  act(() => {
    MockResizeObserver.instances
      .filter((observer) => observer.elements.has(element))
      .forEach((observer) => observer.notify(element, width));
  });
};

const originalResizeObserver = window.ResizeObserver;
const fetchMock = vi.fn();

beforeEach(() => {
  MockResizeObserver.instances = [];
  window.ResizeObserver = MockResizeObserver as unknown as typeof ResizeObserver;
  vi.stubGlobal('fetch', fetchMock);
  fetchMock.mockReset();
});

afterEach(() => {
  window.ResizeObserver = originalResizeObserver;
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

const renderPage = () =>
  render(
    <MemoryRouter initialEntries={['/campaigns/12']}>
      <Routes>
        <Route path="/campaigns/:campaignId" element={<CampaignDetailPage />} />
      </Routes>
    </MemoryRouter>,
  );

/** Waits for the campaign and returns the band root (`[data-band]` of the page container). */
const pageRoot = async (container: HTMLElement): Promise<HTMLElement> => {
  await screen.findByRole('heading', { level: 1, name: 'Sorteio de verão' });
  const root = container.querySelector<HTMLElement>('[data-band]');
  if (!root) throw new Error('page root not found');
  return root;
};

const publicSpies = () => [
  vi.spyOn(publicService, 'getCampaignDetails'),
  vi.spyOn(publicService, 'getCampaign'),
  vi.spyOn(publicService, 'getLeaderboard'),
  vi.spyOn(publicService, 'getMyEntries'),
  vi.spyOn(publicService, 'register'),
  vi.spyOn(publicService, 'completeEntry'),
  vi.spyOn(publicService, 'trackView'),
];

describe('CampaignDetailPage preview (feature 015)', () => {
  it('loads the campaign like the builder: full owner read, organizer tasks and every prize in full', async () => {
    const { container } = renderPage();
    await pageRoot(container);
    expect(fixtures.getCampaignFull).toHaveBeenCalledWith(12);
    expect(fixtures.listEntryMethods).toHaveBeenCalledWith(12);
    expect(fixtures.listPrizes).toHaveBeenCalledWith(12);
    await vi.waitFor(() => expect(fixtures.getPrizeById).toHaveBeenCalledWith(70));
    // The GraphQL fallback of the tasks is not needed when the organizer list answers.
    expect(fixtures.getCampaignById).not.toHaveBeenCalled();
  });

  it('narrow (< 896 px): "Ver preview" button in the header, no side panel', async () => {
    const { container } = renderPage();
    const root = await pageRoot(container);
    resize(root, 704);
    expect(root).toHaveAttribute('data-band', 'narrow');
    expect(await screen.findByRole('button', { name: 'campaignBuilder.preview.open' })).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'campaignBuilder.preview.regionLabel' })).not.toBeInTheDocument();
  });

  it('medium (896–1279 px): content | 301 px column with the preview at 75 %', async () => {
    const { container } = renderPage();
    const root = await pageRoot(container);
    resize(root, 1046);
    expect(root).toHaveAttribute('data-band', 'medium');
    const region = await screen.findByRole('region', { name: 'campaignBuilder.preview.regionLabel' });
    expect(region.className).toContain('w-[281px]');
    expect(screen.getByTestId('campaign-preview-content').className).toContain('[zoom:0.75]');
    expect(screen.queryByRole('button', { name: 'campaignBuilder.preview.open' })).not.toBeInTheDocument();
    const grid = region.closest('aside')?.parentElement;
    expect(grid?.className).toContain('@builder-medium/detail:grid-cols-[minmax(0,1fr)_301px]');
    expect(grid?.className).toContain('@builder-wide/detail:grid-cols-[minmax(0,1fr)_399px]');
    expect(screen.getByText('campaignDetail.preview.note')).toBeInTheDocument();
  });

  it('wide (≥ 1280 px): the preview at 100 % shows the saved campaign, its tasks and prizes', async () => {
    const { container } = renderPage();
    const root = await pageRoot(container);
    resize(root, 1280);
    expect(root).toHaveAttribute('data-band', 'wide');
    const region = await screen.findByRole('region', { name: 'campaignBuilder.preview.regionLabel' });
    expect(region.className).toContain('w-[375px]');
    const content = screen.getByTestId('campaign-preview-content');
    expect(content.className).toContain('[zoom:1]');
    expect(content).toHaveAttribute('inert');
    expect((await within(content).findAllByText('Visite o site salvo')).length).toBeGreaterThan(0);
    expect(within(content).getAllByText('Fone de ouvido').length).toBeGreaterThan(0);
  });

  it('the main column keeps the numbers, the charts, the shortcuts and the embed code', async () => {
    const { container } = renderPage();
    const root = await pageRoot(container);
    resize(root, 1280);
    const main = container.querySelector<HTMLElement>('.\\@container\\/main');
    expect(main).not.toBeNull();
    const scope = within(main as HTMLElement);
    expect(await scope.findByText('campaignDetail.participants')).toBeInTheDocument();
    expect(scope.getByRole('region', { name: 'campaignDetail.daily.title' })).toBeInTheDocument();
    expect(scope.getByRole('region', { name: 'campaignDetail.entries.title' })).toBeInTheDocument();
    expect(scope.getByRole('heading', { name: 'campaignDetail.manageTitle' })).toBeInTheDocument();
    expect(scope.getByRole('region', { name: 'embedCode.title' })).toBeInTheDocument();
  });

  it('the preview never calls publicService (no track-view) nor the network', async () => {
    const spies = publicSpies();
    const { container } = renderPage();
    const root = await pageRoot(container);
    resize(root, 1280);
    await screen.findByRole('region', { name: 'campaignBuilder.preview.regionLabel' });
    resize(root, 704);
    await screen.findByRole('button', { name: 'campaignBuilder.preview.open' });
    await new Promise((resolve) => setTimeout(resolve, 0));
    spies.forEach((spy) => expect(spy).not.toHaveBeenCalled());
    expect(fetchMock).not.toHaveBeenCalled();
  });
});
