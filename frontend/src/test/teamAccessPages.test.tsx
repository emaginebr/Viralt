// T028 / T034 (feature 016, US2/US3, docs/design/teams.md §6): "Time de {dono}" badge, "Time"
// filter of the campaign list, actions hidden for a reader, participants without personal data and
// the builder brand selector grouped by owner.
import type { ContextType } from 'react';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import CampaignSearchPage from '../Pages/CampaignSearchPage';
import ParticipantListPage from '../Pages/ParticipantListPage';
import BrandCard from '../Pages/BrandListPage/BrandCard';
import BrandPicker from '../Pages/CampaignBuilderPage/steps/BrandPicker';
import CampaignContext from '../Contexts/CampaignContext';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';
import type { CampaignGetResult, CampaignInfo } from '../types/campaign';
import type { ClientInfo } from '../types/client';
import type { Membership } from '../types/team';
import type { AccessInfo } from '../types/access';
import { createBrandHookMock, makeBrand } from './brandHookMock';

// react-i18next: `key` or `key|{params}`.
vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>): string =>
    (options && Object.keys(options).length > 0 ? `${key}|${JSON.stringify(options)}` : key);
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

vi.mock('sonner', () => ({ toast: { success: vi.fn(), error: vi.fn(), info: vi.fn() } }));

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
  team: {
    memberships: [] as unknown[],
    loadMemberships: vi.fn(async () => undefined),
  },
  client: {
    clients: [] as unknown[],
    loading: false,
    error: null as string | null,
    loadClients: vi.fn(async () => undefined),
    disqualifyClient: vi.fn(),
    deleteClient: vi.fn(),
    clearError: vi.fn(),
    getAnswers: vi.fn(async () => ({
      sucesso: true, mensagem: null as string | null, erros: null as string[] | null, answers: [] as unknown[],
    })),
    listSubmissions: vi.fn(async () => ({
      sucesso: true, mensagem: null as string | null, erros: null as string[] | null, submissions: [] as unknown[],
    })),
    exportNewsletter: vi.fn(),
  },
  entry: {
    listEntryMethods: vi.fn(async () => ({
      sucesso: true, mensagem: null as string | null, erros: null as string[] | null, entryMethods: [] as unknown[],
    })),
  },
}));

vi.mock('../hooks/useCampaign', () => ({ useCampaign: () => mocks.campaign, default: () => mocks.campaign }));
vi.mock('../hooks/useBrand', () => ({ useBrand: () => mocks.brand.current, default: () => mocks.brand.current }));
vi.mock('../hooks/useTeam', () => ({ useTeam: () => mocks.team, default: () => mocks.team }));
vi.mock('../hooks/useClient', () => ({ useClient: () => mocks.client, default: () => mocks.client }));
vi.mock('../hooks/useCampaignEntry', () => ({ useCampaignEntry: () => mocks.entry, default: () => mocks.entry }));
// Signed-in user 7 (Ana); Carla (3) owns the team.
vi.mock('../hooks/useCurrentUserId', () => ({ useCurrentUserId: () => 7, default: () => 7 }));

const READER: AccessInfo = { role: 'reader', canWrite: false, canViewPersonalData: false };
const WRITER: AccessInfo = { role: 'writer', canWrite: true, canViewPersonalData: true };
const CARLA = { userId: 3, name: 'Carla Mendes' };

const OWN_BRAND = makeBrand({ brandId: 1, name: 'Pontua' });
const TEAM_BRAND = makeBrand({ brandId: 2, name: 'Padaria Sol', slug: 'padaria-sol', owner: CARLA, access: READER });
const TEAM_WRITE_BRAND = makeBrand({ brandId: 4, name: 'Café Lua', slug: 'cafe-lua', owner: CARLA, access: WRITER });

const campaign = (campaignId: number, title: string, extra: Partial<CampaignInfo> = {}): CampaignInfo => {
  const value: Partial<CampaignInfo> = {
    campaignId, title, status: 2, brandId: 1, slug: `c-${campaignId}`, entryType: 1, startTime: null,
    endTime: null, isPublished: true, totalEntries: 0, totalParticipants: 0,
    brand: { brandId: 1, name: 'Pontua', logoImageUrl: null },
    ...extra,
  };
  return value as CampaignInfo;
};

const membership = (overrides: Partial<Membership> = {}): Membership => ({
  ownerUserId: 3, ownerName: 'Carla Mendes', joinedAt: '2026-11-01T10:00:00', writeBrandIds: [], ...overrides,
});

const LocationProbe = () => {
  const location = useLocation();
  return <output data-testid="location-search">{location.search}</output>;
};

const search = (): URLSearchParams => new URLSearchParams(screen.getByTestId('location-search').textContent ?? '');

beforeEach(() => {
  vi.clearAllMocks();
  mocks.brand.current = createBrandHookMock([OWN_BRAND, TEAM_BRAND]);
  mocks.team.memberships = [];
  mocks.campaign.campaigns = [];
  mocks.client.clients = [];
});

describe('BrandCard (teams.md §6.1)', () => {
  const renderCard = (brand = TEAM_BRAND) =>
    render(
      <MemoryRouter>
        <BrandCard brand={brand} networks={[]} onDelete={vi.fn()} />
      </MemoryRouter>,
    );

  it('own brand: no team badge, "Editar" and the menu with delete', async () => {
    const user = userEvent.setup();
    renderCard(OWN_BRAND);
    expect(screen.queryByText(/access\.teamOf/)).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: /brands\.card\.editAria/ })).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: /brands\.card\.moreActions/ }));
    expect(await screen.findByRole('menuitem', { name: 'brands.card.delete' })).toBeInTheDocument();
  });

  it('team brand with read access: "Time de Carla" + "Só leitura", "Ver" and no menu', () => {
    renderCard(TEAM_BRAND);
    expect(screen.getByText('access.teamOf|{"name":"Carla"}')).toBeInTheDocument();
    expect(screen.getByText('access.readOnly')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /brands\.card\.viewAria/ })).toHaveTextContent('brands.view');
    expect(screen.queryByRole('button', { name: /brands\.card\.moreActions/ })).not.toBeInTheDocument();
  });

  it('team brand with write access: "Pode editar", new campaign but never delete', async () => {
    const user = userEvent.setup();
    renderCard(TEAM_WRITE_BRAND);
    expect(screen.getByText('access.canWrite')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: /brands\.card\.moreActions/ }));
    expect(await screen.findByRole('menuitem', { name: 'brands.card.newCampaign' })).toBeInTheDocument();
    expect(screen.queryByRole('menuitem', { name: 'brands.card.delete' })).not.toBeInTheDocument();
  });
});

describe('CampaignSearchPage: "Time" filter and reader rows (teams.md §6.2)', () => {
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

  const teamSelect = (): HTMLSelectElement => screen.getByLabelText('campaignSearch.teamLabel') as HTMLSelectElement;
  const brandSelect = (): HTMLSelectElement => screen.getByLabelText('campaignSearch.brandLabel') as HTMLSelectElement;

  it('is hidden without memberships', async () => {
    renderList();
    await waitFor(() => expect(mocks.team.loadMemberships).toHaveBeenCalled());
    expect(screen.queryByLabelText('campaignSearch.teamLabel')).not.toBeInTheDocument();
  });

  it('lists "Todos os times", "Meu time" and one option per team; choosing a team filters on the server', async () => {
    const user = userEvent.setup();
    mocks.team.memberships = [membership()];
    renderList();

    const select = await waitFor(() => teamSelect());
    expect(Array.from(select.options).map((option) => option.textContent)).toEqual([
      'campaignSearch.teamAll', 'campaignSearch.teamMine', 'access.teamOf|{"name":"Carla Mendes"}',
    ]);

    await user.selectOptions(teamSelect(), '3');
    await waitFor(() => expect(mocks.campaign.loadCampaigns).toHaveBeenLastCalledWith(50, { brandId: null, ownerUserId: 3 }));
    expect(search().get('team')).toBe('3');
    // The brand filter only offers the brands of that team.
    expect(Array.from(brandSelect().options).map((option) => option.textContent)).toEqual([
      'campaignSearch.brandAll', 'Padaria Sol',
    ]);
  });

  it('"Meu time" filters by the signed-in user and is cleared by "Limpar filtros"', async () => {
    const user = userEvent.setup();
    mocks.team.memberships = [membership()];
    renderList('/campaigns?team=me');

    await waitFor(() => expect(mocks.campaign.loadCampaigns).toHaveBeenLastCalledWith(50, { brandId: null, ownerUserId: 7 }));
    await waitFor(() => expect(teamSelect().value).toBe('me'));
    expect(Array.from(brandSelect().options).map((option) => option.textContent)).toEqual([
      'campaignSearch.brandAll', 'Pontua',
    ]);

    // Empty list: the filter bar and the empty state both offer "Limpar filtros"; the bar comes first.
    await user.click(screen.getAllByRole('button', { name: 'shared.clearFilters' })[0]);
    expect(search().get('team')).toBeNull();
    await waitFor(() => expect(mocks.campaign.loadCampaigns).toHaveBeenLastCalledWith(50, { brandId: null }));
  });

  it('a team the user left falls back to every team', async () => {
    mocks.team.memberships = [membership()];
    renderList('/campaigns?team=99');
    await waitFor(() => expect(search().get('team')).toBeNull());
  });

  it('empty result with the team filter: "Nenhuma campanha neste time."', async () => {
    mocks.team.memberships = [membership()];
    renderList('/campaigns?team=3');
    expect(await screen.findByText('campaignSearch.emptyTeam')).toBeInTheDocument();
  });

  it('team campaign row: badge, "Ver" instead of "Editar", no delete nor moderation for a reader', async () => {
    const user = userEvent.setup();
    mocks.campaign.campaigns = [
      campaign(1, 'Minha campanha'),
      campaign(2, 'Lançamento', { brandId: 2, owner: CARLA, access: READER }),
    ];
    renderList();

    expect(await screen.findByRole('link', { name: 'campaignSearch.actions.editNamed|{"title":"Minha campanha"}' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'campaignSearch.actions.editNamed|{"title":"Lançamento"}' })).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'campaignSearch.actions.viewNamed|{"title":"Lançamento"}' }))
      .toHaveAttribute('href', '/campaigns/2');
    expect(screen.getAllByText('access.teamOf|{"name":"Carla"}')).toHaveLength(1);

    await user.click(screen.getByRole('button', { name: 'campaignSearch.actions.moreNamed|{"title":"Lançamento"}' }));
    const menu = await screen.findByRole('menu');
    expect(within(menu).queryByRole('menuitem', { name: 'campaignSearch.actions.delete' })).not.toBeInTheDocument();
    expect(within(menu).queryByRole('menuitem', { name: 'campaignSearch.actions.submissions' })).not.toBeInTheDocument();
    expect(within(menu).getByRole('menuitem', { name: 'campaignSearch.actions.winnersView' })).toBeInTheDocument();
  });
});

describe('ParticipantListPage without personal data (teams.md §6.4)', () => {
  const client: ClientInfo = {
    clientId: 1, campaignId: 12, createdAt: '2026-11-02T10:00:00', token: 't', name: 'Bia', email: 'bia@example.com',
    phone: '', birthday: null, status: null, referralToken: null, referredByClientId: null, ipAddress: null,
    countryCode: null, userAgent: null, totalEntries: 5, emailVerified: true, isWinner: false, isDisqualified: false,
  };

  const renderPage = (access: AccessInfo | undefined) => {
    const getCampaignFull = vi.fn(async (): Promise<CampaignGetResult> => ({
      sucesso: true, mensagem: null, erros: null,
      campaign: campaign(12, 'Lançamento', access ? { owner: CARLA, access } : {}),
    }));
    const value = { getCampaignFull } as unknown as ContextType<typeof CampaignContext>;
    return render(
      <MemoryRouter initialEntries={['/campaigns/12/participants']}>
        <CampaignContext.Provider value={value}>
          <ConfirmProvider>
            <Routes>
              <Route path="/campaigns/:campaignId/participants" element={<ParticipantListPage />} />
            </Routes>
          </ConfirmProvider>
        </CampaignContext.Provider>
      </MemoryRouter>,
    );
  };

  it('reader: notice, no e-mail column, no exports, no actions, and no personal-data calls', async () => {
    mocks.client.clients = [client];
    renderPage(READER);

    expect(await screen.findByText('access.personalHiddenTitle')).toBeInTheDocument();
    expect(screen.getByText('Bia')).toBeInTheDocument();
    expect(screen.queryByRole('columnheader', { name: 'participantList.columns.email' })).not.toBeInTheDocument();
    expect(screen.queryByRole('columnheader', { name: 'participantList.columns.actions' })).not.toBeInTheDocument();
    expect(screen.queryByText('bia@example.com')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'participantList.exportCsv' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'participantList.exportJson' })).not.toBeInTheDocument();
    expect(mocks.client.getAnswers).not.toHaveBeenCalled();
    expect(mocks.client.listSubmissions).not.toHaveBeenCalled();
    expect(mocks.entry.listEntryMethods).not.toHaveBeenCalled();
  });

  it('missing access (owner): e-mail, exports and actions as before', async () => {
    mocks.client.clients = [client];
    renderPage(undefined);

    expect(await screen.findByRole('columnheader', { name: 'participantList.columns.email' })).toBeInTheDocument();
    expect(screen.getByText('bia@example.com')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'participantList.exportCsv' })).toBeInTheDocument();
    expect(screen.queryByText('access.personalHiddenTitle')).not.toBeInTheDocument();
    await waitFor(() => expect(mocks.client.getAnswers).toHaveBeenCalledWith(12));
  });
});

describe('BrandPicker grouped by owner (teams.md §6.5)', () => {
  const renderPicker = (value: number | null) =>
    render(
      <MemoryRouter>
        <BrandPicker
          brands={[OWN_BRAND, TEAM_WRITE_BRAND]}
          count={1}
          max={10}
          status="ready"
          value={value}
          onChange={vi.fn()}
          locked={false}
          selected={null}
          showError={false}
          refreshing={false}
          refreshedAt={0}
          onRefresh={vi.fn()}
        />
      </MemoryRouter>,
    );

  it('"Suas marcas" first, then "Time de {dono}" with its brands', () => {
    renderPicker(null);
    const own = screen.getByRole('group', { name: 'campaignBuilder.basic.ownBrands' });
    const team = screen.getByRole('group', { name: 'access.teamOf|{"name":"Carla Mendes"}' });
    expect(within(own).getByRole('radio', { name: /Pontua/ })).toBeInTheDocument();
    expect(within(team).getByRole('radio', { name: /Café Lua/ })).toBeInTheDocument();
    expect(own.compareDocumentPosition(team) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(screen.queryByTestId('team-brand-hint')).not.toBeInTheDocument();
  });

  it('a team brand chosen: "A campanha será do time de {dono}…"', () => {
    renderPicker(4);
    expect(screen.getByTestId('team-brand-hint')).toHaveTextContent('campaignBuilder.basic.teamBrandHint|{"owner":"Carla Mendes"}');
  });

  it('only own brands: no groups (same picker as before)', () => {
    render(
      <MemoryRouter>
        <BrandPicker
          brands={[OWN_BRAND]} count={1} max={10} status="ready" value={null} onChange={vi.fn()} locked={false}
          selected={null} showError={false} refreshing={false} refreshedAt={0} onRefresh={vi.fn()}
        />
      </MemoryRouter>,
    );
    expect(screen.queryByRole('group', { name: 'campaignBuilder.basic.ownBrands' })).not.toBeInTheDocument();
    expect(screen.getByRole('radio', { name: /Pontua/ })).toBeInTheDocument();
  });
});
