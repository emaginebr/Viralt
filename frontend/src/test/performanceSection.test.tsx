// T015 (feature 015, US1): "Cadastros por dia" and "Tarefas com mais retorno" on the campaign page
// (docs/design/campaign-detail.md §3–§5): one request feeds both cards; loading, empty, "starts on",
// no completions, error with "Tentar de novo"; the equivalent tables carry the same values.
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import PerformanceSection from '../Pages/CampaignDetailPage/PerformanceSection';
import type { CampaignPerformance } from '../types/analytics';

// react-i18next: t() returns the key, followed by the interpolated values when there are any.
vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>): string =>
    (options ? `${key} ${Object.entries(options).map(([name, value]) => `${name}=${String(value)}`).join(' ')}` : key);
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt-BR', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const { getCampaignPerformance } = vi.hoisted(() => ({ getCampaignPerformance: vi.fn() }));
vi.mock('../Services/analyticsService', () => ({ analyticsService: { getCampaignPerformance } }));

const performance = (overrides: Partial<CampaignPerformance> = {}): CampaignPerformance => ({
  campaignId: 12,
  timezone: 'America/Sao_Paulo',
  from: '2027-01-11',
  to: '2027-01-14',
  totalParticipants: 7,
  daily: [
    { date: '2027-01-11', registrations: 3 },
    { date: '2027-01-12', registrations: 0 },
    { date: '2027-01-13', registrations: 1 },
    { date: '2027-01-14', registrations: 3 },
  ],
  entries: [
    { entryId: 42, title: 'Código secreto', entryType: 8, completions: 0, points: 0, participants: 0 },
    { entryId: 40, title: 'Siga no Instagram', entryType: 2, completions: 6, points: 18, participants: 6 },
    { entryId: 41, title: 'Visite o site', entryType: 1, completions: 4, points: 8, participants: 4 },
  ],
  sucesso: true,
  mensagem: null,
  erros: null,
  ...overrides,
});

const renderSection = (startTime: string | null = '2027-01-11T03:00:00') =>
  render(
    <MemoryRouter>
      <PerformanceSection campaignId={12} startTime={startTime} />
    </MemoryRouter>,
  );

const dailyCard = () => screen.getByRole('region', { name: 'campaignDetail.daily.title' });
const entriesCard = () => screen.getByRole('region', { name: 'campaignDetail.entries.title' });

beforeEach(() => {
  getCampaignPerformance.mockReset();
});

describe('PerformanceSection', () => {
  it('loading: both cards busy with skeletons, no "Ver como tabela"', () => {
    getCampaignPerformance.mockReturnValue(new Promise(() => undefined));
    renderSection();
    expect(getCampaignPerformance).toHaveBeenCalledTimes(1);
    expect(getCampaignPerformance).toHaveBeenCalledWith(12);
    expect(dailyCard()).toHaveAttribute('aria-busy', 'true');
    expect(entriesCard()).toHaveAttribute('aria-busy', 'true');
    expect(screen.getAllByRole('status')).toHaveLength(2);
    expect(screen.queryByRole('button', { name: 'campaignDetail.performance.showTable' })).not.toBeInTheDocument();
  });

  it('daily chart: one bar per day (zeros included), subtitle with total/period/timezone and the best day', async () => {
    getCampaignPerformance.mockResolvedValue(performance());
    renderSection();
    const list = await within(dailyCard()).findByRole('list', { name: 'campaignDetail.daily.title' });
    const bars = within(list).getAllByRole('listitem');
    expect(bars.map((bar) => bar.getAttribute('data-value'))).toEqual(['3', '0', '1', '3']);
    // Best day: tie → the most recent one (14/01).
    expect(bars[3].getAttribute('aria-label')).toContain('campaignDetail.daily.bestSuffix');
    expect(bars[0].getAttribute('aria-label')).not.toContain('campaignDetail.daily.bestSuffix');

    const card = dailyCard();
    expect(card).toHaveAccessibleDescription(/count=7/);
    expect(card).toHaveAccessibleDescription(/from=11\/01\/2027 to=14\/01\/2027 timezone=America\/Sao_Paulo/);
    expect(within(card).getByText(/campaignDetail\.daily\.bestDay/)).toHaveTextContent('date=14/01/2027');

    // Equivalent table (sr-only): same days and values, in order.
    const table = within(card).getByRole('table');
    expect(within(table).getAllByRole('rowheader')).toHaveLength(4);
    expect(within(table).getAllByRole('rowheader')[0]).toHaveTextContent('11/01/2027');
    expect(within(table).getAllByRole('cell').map((cell) => cell.textContent)).toEqual(['3', '0', '1', '3']);
  });

  it('tasks: ordered by completions, zeros last, and the same order and values in the table', async () => {
    const user = userEvent.setup();
    getCampaignPerformance.mockResolvedValue(performance());
    renderSection();
    const list = await within(entriesCard()).findByRole('list', { name: 'campaignDetail.entries.title' });
    const rows = within(list).getAllByRole('listitem');
    expect(rows.map((row) => row.getAttribute('data-entry-id'))).toEqual(['40', '41', '42']);
    expect(rows[0].getAttribute('aria-label')).toContain('title=Siga no Instagram completions=6 points=18 participants=6');
    expect(rows[2].getAttribute('aria-label')).toContain('campaignDetail.entries.rowNone');
    expect(within(rows[2]).getByText('campaignDetail.entries.none')).toBeInTheDocument();
    expect(within(rows[0]).getByText('campaignDetail.entries.top')).toBeInTheDocument();

    await user.click(within(entriesCard()).getByRole('button', { name: 'campaignDetail.performance.showTable' }));
    expect(within(entriesCard()).queryByRole('list')).not.toBeInTheDocument();
    const table = within(entriesCard()).getByRole('table');
    const tableRows = within(table).getAllByRole('row').slice(1);
    expect(tableRows.map((row) => within(row).getByRole('rowheader').textContent)).toEqual([
      expect.stringContaining('Siga no Instagram'),
      expect.stringContaining('Visite o site'),
      expect.stringContaining('Código secreto'),
    ]);
    expect(within(tableRows[0]).getAllByRole('cell').map((cell) => cell.textContent)).toEqual(['6', '18', '6']);
    expect(within(tableRows[2]).getAllByRole('cell').map((cell) => cell.textContent)).toEqual(['0', '0', '0']);
  });

  it('no completions yet: the note above the list', async () => {
    getCampaignPerformance.mockResolvedValue(performance({
      entries: [{ entryId: 1, title: 'A', entryType: 1, completions: 0, points: 0, participants: 0 }],
    }));
    renderSection();
    expect(await screen.findByText('campaignDetail.entries.noneYet')).toBeInTheDocument();
  });

  it('empty campaign: "Ainda não há cadastros" and "Esta campanha ainda não tem tarefas" with the edit link', async () => {
    getCampaignPerformance.mockResolvedValue(performance({
      from: null, to: null, totalParticipants: 0, daily: [], entries: [],
    }));
    renderSection('2020-01-01T00:00:00');
    expect(await screen.findByText('campaignDetail.daily.empty')).toBeInTheDocument();
    expect(screen.getByText('campaignDetail.daily.emptyHint')).toBeInTheDocument();
    expect(screen.getByText('campaignDetail.entries.empty')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'campaignDetail.entries.add' })).toHaveAttribute('href', '/campaigns/12/edit');
    expect(screen.queryByRole('button', { name: 'campaignDetail.performance.showTable' })).not.toBeInTheDocument();
  });

  it('future campaign without registrations: "A campanha começa em …"', async () => {
    getCampaignPerformance.mockResolvedValue(performance({ from: null, to: null, totalParticipants: 0, daily: [] }));
    renderSection('2099-06-01T12:00:00');
    expect(await screen.findByText(/campaignDetail\.daily\.startsOn date=/)).toBeInTheDocument();
    expect(screen.queryByText('campaignDetail.daily.empty')).not.toBeInTheDocument();
  });

  it('error: both cards show the failure; "Tentar de novo" repeats the single request', async () => {
    const user = userEvent.setup();
    getCampaignPerformance.mockRejectedValueOnce(new Error('404')).mockResolvedValueOnce(performance());
    renderSection();
    expect(await within(dailyCard()).findByText('campaignDetail.performance.failed')).toBeInTheDocument();
    expect(within(entriesCard()).getByText('campaignDetail.performance.failed')).toBeInTheDocument();
    // Announced once (the second alert is silent).
    expect(screen.getAllByRole('alert')).toHaveLength(1);

    await user.click(within(dailyCard()).getByRole('button', { name: 'campaignDetail.performance.retry' }));
    await waitFor(() => expect(getCampaignPerformance).toHaveBeenCalledTimes(2));
    expect(await within(dailyCard()).findByRole('list')).toBeInTheDocument();
    expect(screen.queryByText('campaignDetail.performance.failed')).not.toBeInTheDocument();
  });
});
