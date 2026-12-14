// T042: regressions for the axe findings in specs/004-constitution-transition/a11y.md, for the
// campaign status mapping (backend: 0 Draft, 1 Scheduled, 2 Active, 3 Ended, 4 Paused, 5 Archived)
// and for the campaign type mapping (backend `entry_type`: 1 Sorteio, 2 Leaderboard, 3 Contest, 4 Cupom).
import { render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import DashboardPage from '../Pages/DashboardPage';
import CampaignDetailPage from '../Pages/CampaignDetailPage';
import {
  CampaignStatusBadge, DEFAULT_ENTRY_TYPE, ENTRY_TYPE_VALUES, entryTypeKey,
} from '../Components/CampaignStatusBadge';
import { Input } from '../Components/ui/Input';

// react-i18next: t() returns the key.
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const { getCampaignAnalytics } = vi.hoisted(() => ({ getCampaignAnalytics: vi.fn() }));

vi.mock('../Services/analyticsService', () => ({
  analyticsService: {
    getDashboardAnalytics: () =>
      Promise.resolve({ activeCampaigns: 1, totalParticipantsAll: 3, totalEntriesAll: 10 }),
    getCampaignAnalytics,
    // Feature 015: the performance charts of the detail page (not under test here).
    getCampaignPerformance: () => new Promise(() => undefined),
  },
}));

// Feature 018: the dashboard reads the overview, the plan (billing) and the user name.
vi.mock('../Services/dashboardService', () => ({
  dashboardService: {
    getOverview: () => Promise.resolve({
      sucesso: true, mensagem: null, erros: null,
      days: 30, timezone: 'America/Sao_Paulo', from: '2026-11-14', to: '2026-12-13',
      totals: { campaigns: 1, activeCampaigns: 1, participants: 3, points: 10, referrals: 0, views: 5 },
      periodParticipants: 3, daily: [], entryTypes: [], topCampaigns: [],
    }),
  },
  browserTimeZone: () => 'America/Sao_Paulo',
}));
vi.mock('../hooks/useAuth', () => {
  const auth = { user: { userId: 1, name: 'Ana', email: 'ana@x.com', emailConfirmed: true } };
  return { useAuth: () => auth, default: () => auth };
});
vi.mock('../hooks/useBilling', () => {
  const billing = {
    subscription: null as unknown, subscriptionState: 'loading', plans: [] as unknown[],
    loadPlans: () => Promise.resolve(), loadSubscription: () => Promise.resolve(),
  };
  return { useBilling: () => billing, useOptionalBilling: () => billing, default: () => billing };
});

// The campaign row keeps stale counters (0): the detail page must show the analytics numbers.
// Feature 015: the page reads the campaign in full (REST, like the builder) for the preview.
vi.mock('../hooks/useCampaign', () => {
  const result = () => Promise.resolve({
    sucesso: true,
    mensagem: null as string | null,
    erros: null as string[] | null,
    entryMethods: [],
    campaign: {
      campaignId: 5,
      title: 'Summer',
      description: '',
      status: 2,
      slug: null as string | null,
      entryType: 1,
      startTime: null as string | null,
      endTime: null as string | null,
      totalEntries: 0,
      totalParticipants: 0,
      viewCount: 100,
    },
  });
  const hook = { getCampaignById: result, getCampaignFull: result };
  return { useCampaign: () => hook };
});
vi.mock('../hooks/usePrize', () => {
  const hook = {
    listByCampaign: () => Promise.resolve({ sucesso: true, mensagem: null, erros: null, prizes: [] }),
    getPrizeById: () => Promise.resolve({ sucesso: false, mensagem: null, erros: null, prize: null }),
  };
  return { usePrize: () => hook };
});
vi.mock('../hooks/useCampaignEntry', () => {
  const hook = {
    listEntryMethods: () => Promise.resolve({ sucesso: true, mensagem: null, erros: null, entryMethods: [] }),
  };
  return { useCampaignEntry: () => hook };
});
vi.mock('../hooks/useBrand', async () => {
  const { createBrandHookMock } = await import('./brandHookMock');
  const brand = createBrandHookMock();
  return { useBrand: () => brand, default: () => brand };
});

const renderCampaignDetail = () =>
  render(
    <MemoryRouter initialEntries={['/campaigns/5']}>
      <Routes>
        <Route path="/campaigns/:campaignId" element={<CampaignDetailPage />} />
      </Routes>
    </MemoryRouter>,
  );

describe('DashboardPage stats <dl>', () => {
  it('only has <div> groups, each holding one <dt> followed by its <dd> values', async () => {
    render(
      <MemoryRouter>
        <DashboardPage />
      </MemoryRouter>,
    );

    const term = await screen.findByText('dashboard.stats.points');
    const list = term.closest('dl');
    expect(list).not.toBeNull();

    const groups = Array.from(list.children);
    expect(groups).toHaveLength(6);
    for (const group of groups) {
      expect(group.tagName).toBe('DIV');
      const tags = Array.from(group.children).map((child) => child.tagName);
      expect(tags[0]).toBe('DT');
      expect(tags.length).toBeGreaterThanOrEqual(2);
      expect(tags.slice(1).every((tag) => tag === 'DD')).toBe(true);
    }

    expect(term.tagName).toBe('DT');
    expect(term.nextElementSibling).toHaveTextContent('10');
  });
});

describe('Input focus ring', () => {
  // T044: Chrome focuses the inner segments of date/time inputs, so the host only matches :focus.
  it.each(['date', 'time', 'datetime-local'])('draws the ring on :focus for type=%s', (type) => {
    render(<Input label="Início" type={type} />);
    expect(screen.getByLabelText('Início')).toHaveClass('focus:outline-2', 'focus:outline-ring');
  });

  it('keeps only the focus-visible ring for text inputs', () => {
    render(<Input label="Nome" />);
    const input = screen.getByLabelText('Nome');
    expect(input).toHaveClass('focus-visible:outline-2');
    expect(input).not.toHaveClass('focus:outline-2');
  });
});

describe('CampaignStatusBadge', () => {
  it.each([
    [0, 'campaignStatus.draft'],
    [1, 'campaignStatus.scheduled'],
    [2, 'campaignStatus.active'],
    [3, 'campaignStatus.ended'],
    [4, 'campaignStatus.paused'],
    [5, 'campaignStatus.archived'],
  ])('maps status %i to %s', (status, key) => {
    render(<CampaignStatusBadge status={status} />);
    expect(screen.getByText(key)).toBeInTheDocument();
  });

  it('renders nothing for an unknown status with hideUnknown', () => {
    const { container } = render(<CampaignStatusBadge status={99} hideUnknown />);
    expect(container).toBeEmptyDOMElement();
  });
});

describe('Campaign entry type mapping', () => {
  it.each([
    [1, 'entryType.draw'],
    [2, 'entryType.leaderboard'],
    [3, 'entryType.contest'],
    [4, 'entryType.coupon'],
  ])('maps entry type %i to %s', (entryType, key) => {
    expect(entryTypeKey(entryType)).toBe(key);
  });

  it.each([0, 5, -1, null, undefined])('falls back to entryType.unknown for %s', (entryType) => {
    expect(entryTypeKey(entryType)).toBe('entryType.unknown');
  });

  it('offers the four types in order and defaults a new campaign to 1 (Sorteio)', () => {
    expect(ENTRY_TYPE_VALUES).toEqual([1, 2, 3, 4]);
    expect(DEFAULT_ENTRY_TYPE).toBe(1);
  });
});

describe('CampaignDetailPage stats', () => {
  beforeEach(() => {
    getCampaignAnalytics.mockReset();
  });

  it('shows the campaignAnalytics numbers in a valid <dl>, not the campaign counters', async () => {
    getCampaignAnalytics.mockResolvedValue({
      totalParticipants: 7, totalEntries: 42, totalViews: 100, conversionRate: 7, referralCount: 0,
    });
    renderCampaignDetail();

    const participants = await screen.findByText('campaignDetail.participants');
    expect(getCampaignAnalytics).toHaveBeenCalledWith(5);

    const list = participants.closest('dl');
    expect(list).not.toBeNull();
    const groups = Array.from(list.children);
    expect(groups).toHaveLength(3);
    for (const group of groups) {
      expect(group.tagName).toBe('DIV');
      expect(Array.from(group.children).map((child) => child.tagName)).toEqual(['DT', 'DD']);
    }

    expect(participants.tagName).toBe('DT');
    expect(participants.nextElementSibling).toHaveTextContent('7');
    expect(screen.getByText('campaignDetail.totalEntries').nextElementSibling).toHaveTextContent('42');
    expect(screen.getByText('campaignDetail.views').nextElementSibling).toHaveTextContent('100');
    expect(screen.getByText('entryType.draw')).toBeInTheDocument();
  });

  it('shows an error alert when campaignAnalytics fails', async () => {
    getCampaignAnalytics.mockRejectedValue(new Error('boom'));
    renderCampaignDetail();

    expect(await screen.findByText('campaignDetail.statsFailed')).toBeInTheDocument();
    expect(screen.queryByText('campaignDetail.participants')).not.toBeInTheDocument();
  });
});
