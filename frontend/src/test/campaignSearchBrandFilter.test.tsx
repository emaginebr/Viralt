// T023 (feature 015, US3): brand filter of the campaign list (docs/design/campaign-detail.md §7,
// research R6). The brand goes to the server (`loadCampaigns(50, { brandId })`), search and status
// stay local, and the three filters live in the URL (`?q=&status=&brand=`).
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import CampaignSearchPage from '../Pages/CampaignSearchPage';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';
import type { CampaignInfo } from '../types/campaign';
import { createBrandHookMock, makeBrand, type BrandHookMock } from './brandHookMock';

// react-i18next: t() returns the key.
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const mocks = vi.hoisted(() => ({
  campaign: {
    campaigns: [] as unknown[],
    loading: false,
    error: null as string | null,
    loadCampaigns: vi.fn(async () => undefined),
    deleteCampaign: vi.fn(),
    clearError: vi.fn(),
  },
  brand: { current: null as unknown },
}));

vi.mock('../hooks/useCampaign', () => ({ useCampaign: () => mocks.campaign }));
vi.mock('../hooks/useBrand', () => ({ useBrand: () => mocks.brand.current, default: () => mocks.brand.current }));
// Feature 016: no team memberships → the "Time" filter stays hidden.
vi.mock('../hooks/useTeam', () => {
  const team = { memberships: [] as unknown[], loadMemberships: async (): Promise<void> => undefined };
  return { useTeam: () => team, default: () => team };
});

const PONTUA = makeBrand({ brandId: 1, name: 'Pontua', logoImageUrl: 'https://cdn.example/pontua.png' });
const PADARIA = makeBrand({ brandId: 2, name: 'Padaria Sol', slug: 'padaria-sol', logoImageUrl: null });

const campaign = (campaignId: number, title: string, status: number, brandId = 1): CampaignInfo => {
  const value: Partial<CampaignInfo> = {
    campaignId, title, status, brandId, slug: `c-${campaignId}`, entryType: 1, startTime: null,
    endTime: null, isPublished: true, totalEntries: 0, totalParticipants: 0,
    brand: { brandId, name: brandId === 1 ? 'Pontua' : 'Padaria Sol', logoImageUrl: null },
  };
  return value as CampaignInfo;
};

/** Shows the current query string, so the tests read what the page wrote to the URL. */
const LocationProbe = () => {
  const location = useLocation();
  return <output data-testid="location-search">{location.search}</output>;
};

const renderList = (path = '/campaigns') =>
  render(
    <MemoryRouter initialEntries={[path]}>
      <ConfirmProvider>
        <Routes>
          <Route path="/campaigns" element={<><CampaignSearchPage /><LocationProbe /></>} />
        </Routes>
      </ConfirmProvider>
    </MemoryRouter>,
  );

const search = (): URLSearchParams => new URLSearchParams(screen.getByTestId('location-search').textContent ?? '');

const brandSelect = (): HTMLSelectElement => screen.getByLabelText('campaignSearch.brandLabel') as HTMLSelectElement;

const setBrands = (mock: BrandHookMock) => { mocks.brand.current = mock; };

describe('CampaignSearchPage: brand filter (feature 015)', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mocks.campaign.campaigns = [
      campaign(1, 'Café da manhã', 2),
      campaign(2, 'Café da tarde', 3),
      campaign(3, 'Pizza', 2),
    ];
    setBrands(createBrandHookMock([PONTUA, PADARIA]));
  });

  it('shows "Marca" with "Todas as marcas" + the brands by name, and loads every brand at first', async () => {
    renderList();

    const select = await waitFor(() => {
      const element = brandSelect();
      expect(element).toBeEnabled();
      return element;
    });
    expect(Array.from(select.options).map((option) => option.textContent)).toEqual([
      'campaignSearch.brandAll', 'Padaria Sol', 'Pontua',
    ]);
    expect(select.value).toBe('');
    expect(mocks.campaign.loadCampaigns).toHaveBeenCalledWith(50, { brandId: null });
    expect(screen.queryByTestId('brand-filter-logo')).not.toBeInTheDocument();
  });

  it('choosing a brand reloads the list on the server and writes ?brand= (with the brand logo)', async () => {
    const user = userEvent.setup();
    renderList();
    await waitFor(() => expect(brandSelect()).toBeEnabled());

    await user.selectOptions(brandSelect(), '1');

    await waitFor(() => expect(mocks.campaign.loadCampaigns).toHaveBeenLastCalledWith(50, { brandId: 1 }));
    expect(search().get('brand')).toBe('1');
    expect(screen.getByTestId('brand-filter-logo')).toHaveAttribute('src', 'https://cdn.example/pontua.png');

    // A brand without logo: no adornment.
    await user.selectOptions(brandSelect(), '2');
    await waitFor(() => expect(mocks.campaign.loadCampaigns).toHaveBeenLastCalledWith(50, { brandId: 2 }));
    expect(screen.queryByTestId('brand-filter-logo')).not.toBeInTheDocument();
  });

  it('reads the three filters from the URL and combines the brand with the search and the status', async () => {
    renderList('/campaigns?brand=1&status=2&q=caf%C3%A9');

    await waitFor(() => expect(brandSelect().value).toBe('1'));
    expect(mocks.campaign.loadCampaigns).toHaveBeenCalledWith(50, { brandId: 1 });
    expect(screen.getByLabelText('campaignSearch.searchLabel')).toHaveValue('café');
    expect(screen.getByLabelText('campaignSearch.statusLabel')).toHaveValue('2');

    expect(screen.getByRole('link', { name: 'Café da manhã' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Café da tarde' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Pizza' })).not.toBeInTheDocument();
  });

  it('writes the search and the status to the URL', async () => {
    const user = userEvent.setup();
    renderList();

    await user.type(screen.getByLabelText('campaignSearch.searchLabel'), 'pi');
    await user.selectOptions(screen.getByLabelText('campaignSearch.statusLabel'), '2');

    expect(search().get('q')).toBe('pi');
    expect(search().get('status')).toBe('2');
    expect(screen.getByRole('link', { name: 'Pizza' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Café da manhã' })).not.toBeInTheDocument();
  });

  it('"Limpar filtros" clears the three filters and reloads every brand', async () => {
    const user = userEvent.setup();
    renderList('/campaigns?brand=1&status=2&q=caf%C3%A9');
    await waitFor(() => expect(brandSelect().value).toBe('1'));

    await user.click(screen.getByRole('button', { name: 'shared.clearFilters' }));

    expect(search().toString()).toBe('');
    expect(brandSelect().value).toBe('');
    await waitFor(() => expect(mocks.campaign.loadCampaigns).toHaveBeenLastCalledWith(50, { brandId: null }));
    expect(screen.getByRole('button', { name: 'shared.clearFilters' })).toBeDisabled();
  });

  it('empty result with the brand filter: "Nenhuma campanha desta marca." + "Limpar filtros"', async () => {
    mocks.campaign.campaigns = [];
    renderList('/campaigns?brand=2');

    expect(await screen.findByText('campaignSearch.emptyBrand')).toBeInTheDocument();
    expect(screen.queryByText('campaignSearch.emptyFiltered')).not.toBeInTheDocument();
    expect(screen.getAllByRole('button', { name: 'shared.clearFilters' }).length).toBeGreaterThan(1);
  });

  it('a brand that is not in the account any more falls back to "Todas" and leaves the URL', async () => {
    renderList('/campaigns?brand=99&status=2');

    await waitFor(() => expect(search().get('brand')).toBeNull());
    expect(search().get('status')).toBe('2');
    await waitFor(() => expect(mocks.campaign.loadCampaigns).toHaveBeenLastCalledWith(50, { brandId: null }));
  });

  it('hides the selector when the account has no brands', async () => {
    setBrands(createBrandHookMock([]));
    renderList();

    await waitFor(() => expect(screen.queryByLabelText('campaignSearch.brandLabel')).not.toBeInTheDocument());
    expect(screen.getByLabelText('campaignSearch.searchLabel')).toBeInTheDocument();
  });

  it('hides the selector when the brands cannot be loaded (the list keeps working)', async () => {
    const failing = createBrandHookMock([PONTUA]);
    failing.loadBrands.mockRejectedValue(new Error('boom'));
    setBrands(failing);
    renderList();

    await waitFor(() => expect(screen.queryByLabelText('campaignSearch.brandLabel')).not.toBeInTheDocument());
    expect(screen.getByRole('link', { name: 'Pizza' })).toBeInTheDocument();
  });
});
