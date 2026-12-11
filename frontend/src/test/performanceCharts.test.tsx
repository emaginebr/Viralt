// T015 (feature 015, US1): chart components of the campaign page (docs/design/campaign-detail.md
// §2.3, §3, §4): values, order, zeros, best day / leader marked with text, roving keyboard,
// scrolling above 60 days and the equivalent table.
import { fireEvent, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import DailyBarChart, {
  bestDayIndex, formatDayDate, formatDayShort, isoDayToUtcDate, valueAxis, xLabelIndexes, type DailyBarDatum,
} from '../Components/charts/DailyBarChart';
import RankedBarList, { hasTopEntry, rankEntries, type RankedEntry } from '../Components/charts/RankedBarList';
import ChartCard from '../Components/charts/ChartCard';
import ChartDataTable from '../Components/charts/ChartDataTable';

const addDays = (iso: string, days: number): string => {
  const date = isoDayToUtcDate(iso);
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
};

const days = (values: number[], start = '2026-12-01'): DailyBarDatum[] =>
  values.map((registrations, index) => ({ date: addDays(start, index), registrations }));

const dailyLabels = {
  list: 'Cadastros por dia',
  bar: (date: string, count: number) => `${date}: ${count} cadastros`,
  bestSuffix: ', melhor dia',
};

const renderDaily = (data: DailyBarDatum[]) =>
  render(<DailyBarChart data={data} locale="pt-BR" idPrefix="t-" labels={dailyLabels} />);

describe('DailyBarChart helpers', () => {
  it('valueAxis: 3–5 integer marks in steps of 1, 2 or 5 × 10^k', () => {
    expect(valueAxis(0).ticks).toEqual([0, 1, 2]);
    expect(valueAxis(1).ticks).toEqual([0, 1, 2]);
    expect(valueAxis(3).ticks).toEqual([0, 1, 2, 3]);
    expect(valueAxis(5).ticks).toEqual([0, 2, 4, 6]);
    expect(valueAxis(10).ticks).toEqual([0, 5, 10]);
    expect(valueAxis(31).ticks).toEqual([0, 10, 20, 30, 40]);
    expect(valueAxis(12345).ticks).toEqual([0, 5000, 10000, 15000]);
    for (let max = 0; max <= 2000; max += 7) {
      const axis = valueAxis(max);
      expect(axis.ticks.length).toBeGreaterThanOrEqual(3);
      expect(axis.ticks.length).toBeLessThanOrEqual(5);
      expect(axis.top).toBeGreaterThanOrEqual(max);
    }
  });

  it('bestDayIndex: the largest day, the most recent on a tie, -1 when all are zero', () => {
    expect(bestDayIndex(days([1, 3, 2]))).toBe(1);
    expect(bestDayIndex(days([1, 3, 3, 0]))).toBe(2);
    expect(bestDayIndex(days([0, 0]))).toBe(-1);
    expect(bestDayIndex([])).toBe(-1);
  });

  it('formats yyyy-MM-dd without moving the day to the browser timezone', () => {
    expect(formatDayShort('2026-12-08', 'pt-BR')).toBe('08/12');
    expect(formatDayShort('2026-12-08', 'en-US')).toBe('12/08');
    expect(formatDayDate('2027-01-01', 'pt-BR')).toBe('01/01/2027');
  });

  it('xLabelIndexes: anchored on the last day; the first day only when 48 px away', () => {
    expect([...xLabelIndexes(10, 3, 0)].sort((a, b) => a - b)).toEqual([0, 3, 6, 9]);
    expect([...xLabelIndexes(10, 4, 20)].sort((a, b) => a - b)).toEqual([1, 5, 9]);
    expect([...xLabelIndexes(10, 4, 50)].sort((a, b) => a - b)).toEqual([0, 1, 5, 9]);
    expect([...xLabelIndexes(1, 1, 0)]).toEqual([0]);
  });
});

describe('DailyBarChart', () => {
  it('renders one focusable bar per day with its value, the zero dash and the best day in text', () => {
    renderDaily(days([2, 0, 5, 1]));
    const list = screen.getByRole('list', { name: 'Cadastros por dia' });
    const bars = within(list).getAllByRole('listitem');
    expect(bars).toHaveLength(4);
    expect(bars.map((bar) => bar.getAttribute('data-value'))).toEqual(['2', '0', '5', '1']);

    // Accessible names: long date + count; the best day says so in text.
    expect(bars[0]).toHaveAccessibleName(/2 cadastros$/);
    expect(bars[2]).toHaveAccessibleName(/5 cadastros, melhor dia$/);
    expect(bars[0].getAttribute('aria-label')).toMatch(/01\/12\/2026/);
    expect(bars.filter((bar) => bar.hasAttribute('data-best'))).toEqual([bars[2]]);
    expect(screen.getByTestId('t-best-marker')).toHaveTextContent('5');

    // Heights against the top of the axis (max 5 → 0, 2, 4, 6).
    const fills = screen.getAllByTestId('t-bar');
    expect(parseFloat(fills[0].style.height)).toBeCloseTo((2 / 6) * 100);
    expect(parseFloat(fills[2].style.height)).toBeCloseTo((5 / 6) * 100);
    expect(fills[2].className).toContain('bg-secondary');
    expect(fills[0].className).toContain('bg-primary');
    // Zero: a 2 px dash, no height.
    expect(fills[1].className).toContain('h-0.5');
    expect(fills[1].style.height).toBe('');
    expect(screen.getAllByTestId('t-y-tick').map((tick) => tick.textContent)).toEqual(['0', '2', '4', '6']);
  });

  it('roving tabindex starts on the last day; arrows, Home/End and PageUp/PageDown move; tooltip follows', async () => {
    const user = userEvent.setup();
    renderDaily(days([1, 2, 3, 4, 5, 6, 7, 8, 9, 10]));
    const bars = screen.getAllByRole('listitem');
    expect(bars.map((bar) => bar.tabIndex)).toEqual([-1, -1, -1, -1, -1, -1, -1, -1, -1, 0]);

    await user.tab();
    expect(bars[9]).toHaveFocus();
    expect(screen.getByTestId('t-tooltip')).toHaveTextContent(/10 cadastros$/);
    expect(screen.getByTestId('t-tooltip')).toHaveAttribute('aria-hidden', 'true');

    await user.keyboard('{ArrowLeft}');
    expect(bars[8]).toHaveFocus();
    expect(bars[8].tabIndex).toBe(0);
    expect(bars[9].tabIndex).toBe(-1);
    expect(screen.getByTestId('t-tooltip')).toHaveTextContent(/9 cadastros$/);

    await user.keyboard('{PageUp}');
    expect(bars[1]).toHaveFocus();
    await user.keyboard('{PageUp}');
    expect(bars[0]).toHaveFocus();
    await user.keyboard('{ArrowLeft}');
    expect(bars[0]).toHaveFocus();
    await user.keyboard('{End}');
    expect(bars[9]).toHaveFocus();
    await user.keyboard('{Home}');
    expect(bars[0]).toHaveFocus();
    await user.keyboard('{PageDown}');
    expect(bars[7]).toHaveFocus();

    await user.keyboard('{Escape}');
    expect(screen.queryByTestId('t-tooltip')).not.toBeInTheDocument();
  });

  it('shows the tooltip on hover and hides it when the pointer leaves', () => {
    renderDaily(days([3, 4]));
    const [first] = screen.getAllByRole('listitem');
    fireEvent.mouseEnter(first);
    expect(screen.getByTestId('t-tooltip')).toHaveTextContent(/3 cadastros$/);
    fireEvent.mouseLeave(first);
    expect(screen.queryByTestId('t-tooltip')).not.toBeInTheDocument();
  });

  it('above 60 days: fixed 10 px columns, a star instead of the number and labels every 7 days', () => {
    const values = Array.from({ length: 90 }, (_, index) => (index === 40 ? 50 : index % 5));
    const { container } = renderDaily(days(values));
    const frame = container.querySelector('[data-scrolling]');
    expect(frame).not.toBeNull();
    const plot = container.querySelector<HTMLElement>('[style*="width: 900px"]');
    expect(plot).not.toBeNull();
    expect(screen.getAllByRole('listitem')).toHaveLength(90);
    expect(screen.getAllByRole('listitem')[0].className).toContain('w-[10px]');
    expect(screen.getByTestId('t-best-marker').querySelector('svg')).not.toBeNull();
    // 89, 82, …, 5 → 13 labels; the last day always has one.
    expect(screen.getAllByTestId('t-x-label')).toHaveLength(13);
  });

  it('one day: a single bar and a single label', () => {
    renderDaily(days([4]));
    expect(screen.getAllByRole('listitem')).toHaveLength(1);
    expect(screen.getAllByTestId('t-x-label')).toHaveLength(1);
  });

  it('renders nothing without days', () => {
    const { container } = renderDaily([]);
    expect(container).toBeEmptyDOMElement();
  });
});

const entry = (overrides: Partial<RankedEntry>): RankedEntry => ({
  entryId: 1, title: 'Tarefa', entryType: 1, completions: 0, points: 0, participants: 0, ...overrides,
});

const rankedLabels = {
  list: 'Tarefas com mais retorno',
  completions: (count: number) => `${count} conclusões`,
  none: 'Nenhuma conclusão',
  detail: (item: RankedEntry) => `${item.points} pontos · ${item.participants} participantes`,
  top: 'Mais retorno',
  row: (rank: number, item: RankedEntry) => `${rank}º ${item.title}: ${item.completions} conclusões`,
};

describe('RankedBarList', () => {
  it('rankEntries: completions desc → points desc → title; zeros last', () => {
    const ranked = rankEntries([
      entry({ entryId: 1, title: 'Zero', completions: 0 }),
      entry({ entryId: 2, title: 'Beta', completions: 5, points: 10 }),
      entry({ entryId: 3, title: 'Gama', completions: 5, points: 20 }),
      entry({ entryId: 4, title: 'Alfa', completions: 5, points: 10 }),
      entry({ entryId: 5, title: 'Delta', completions: 2, points: 4 }),
    ]);
    expect(ranked.map((item) => item.entryId)).toEqual([3, 4, 2, 5, 1]);
    expect(hasTopEntry(ranked)).toBe(false);
    expect(hasTopEntry(rankEntries([entry({ completions: 3 }), entry({ entryId: 2, completions: 1 })]))).toBe(true);
    expect(hasTopEntry([entry({ completions: 0 })])).toBe(false);
  });

  it('renders the rows in order with proportional bars, the leader in text and zeros without a bar', () => {
    render(
      <RankedBarList
        labels={rankedLabels}
        entries={[
          entry({ entryId: 42, title: 'Código secreto', entryType: 8 }),
          entry({ entryId: 41, title: 'Visite o site', entryType: 1, completions: 4, points: 8, participants: 4 }),
          entry({ entryId: 40, title: 'Siga no Instagram', entryType: 2, completions: 8, points: 24, participants: 8 }),
        ]}
      />,
    );
    const list = screen.getByRole('list', { name: 'Tarefas com mais retorno' });
    expect(list.tagName).toBe('OL');
    const rows = within(list).getAllByRole('listitem');
    expect(rows.map((row) => row.getAttribute('data-entry-id'))).toEqual(['40', '41', '42']);
    expect(rows[0]).toHaveAccessibleName('1º Siga no Instagram: 8 conclusões (Mais retorno)');
    expect(rows[1]).toHaveAccessibleName('2º Visite o site: 4 conclusões');

    expect(within(rows[0]).getByText('Mais retorno')).toBeInTheDocument();
    expect(within(rows[1]).queryByText('Mais retorno')).not.toBeInTheDocument();
    expect(within(rows[0]).getByText('24 pontos · 8 participantes')).toBeInTheDocument();
    expect(within(rows[0]).getByText('Siga no Instagram')).toHaveAttribute('title', 'Siga no Instagram');

    const fills = screen.getAllByTestId('ranked-fill');
    expect(fills).toHaveLength(2);
    expect(fills[0].style.width).toBe('100%');
    expect(fills[0].className).toContain('bg-secondary');
    expect(fills[1].style.width).toBe('50%');
    expect(fills[1].style.minWidth).toBe('4px');
    expect(fills[1].className).toContain('bg-primary');

    // Zero: "Nenhuma conclusão", no fill and no detail line.
    expect(within(rows[2]).getByTestId('ranked-value')).toHaveTextContent('Nenhuma conclusão');
    expect(within(rows[2]).queryByTestId('ranked-fill')).not.toBeInTheDocument();
    expect(within(rows[2]).queryByText(/pontos/)).not.toBeInTheDocument();
  });

  it('no leader badge on a tie at the top', () => {
    render(
      <RankedBarList
        labels={rankedLabels}
        entries={[entry({ entryId: 1, title: 'A', completions: 3 }), entry({ entryId: 2, title: 'B', completions: 3 })]}
      />,
    );
    expect(screen.queryByText('Mais retorno')).not.toBeInTheDocument();
  });
});

describe('ChartCard + ChartDataTable', () => {
  const rows = [{ day: 'seg., 07/12/2026', value: 3 }, { day: 'ter., 08/12/2026', value: 0 }];

  const renderCard = (withData = true) => render(
    <ChartCard
      id="c"
      title="Cadastros por dia"
      description="3 cadastros"
      showTableLabel="Ver como tabela"
      showChartLabel="Ver como gráfico"
      chart={withData ? <div data-testid="chart">gráfico</div> : undefined}
      renderTable={withData ? ({ id, visible }) => (
        <ChartDataTable
          id={id}
          visible={visible}
          caption="Cadastros por dia"
          rows={rows}
          rowKey={(row) => row.day}
          columns={[
            { key: 'day', header: 'Data', rowHeader: true, cell: (row) => row.day },
            { key: 'value', header: 'Cadastros', numeric: true, cell: (row) => row.value },
          ]}
        />
      ) : undefined}
    >
      <p>vazio</p>
    </ChartCard>,
  );

  it('keeps the same data as an sr-only table and toggles chart ↔ visible table', async () => {
    const user = userEvent.setup();
    renderCard();
    const section = screen.getByRole('region', { name: 'Cadastros por dia' });
    expect(section).toHaveAccessibleDescription('3 cadastros');
    expect(screen.getByRole('heading', { level: 2, name: 'Cadastros por dia' })).toBeInTheDocument();

    const toggle = screen.getByRole('button', { name: 'Ver como tabela' });
    expect(toggle).toHaveAttribute('aria-expanded', 'false');
    expect(toggle).toHaveAttribute('aria-controls', 'c-table');
    expect(screen.getByTestId('chart')).toBeInTheDocument();
    const hidden = document.getElementById('c-table');
    expect(hidden).toHaveClass('sr-only');
    expect(hidden).not.toHaveAttribute('tabindex');
    const table = within(hidden as HTMLElement).getByRole('table');
    expect(within(table).getAllByRole('rowheader').map((cell) => cell.textContent)).toEqual(['seg., 07/12/2026', 'ter., 08/12/2026']);
    expect(within(table).getAllByRole('cell').map((cell) => cell.textContent)).toEqual(['3', '0']);

    await user.click(toggle);
    expect(screen.queryByTestId('chart')).not.toBeInTheDocument();
    const visible = document.getElementById('c-table');
    expect(visible).not.toHaveClass('sr-only');
    expect(visible).toHaveAttribute('tabindex', '0');
    expect(screen.getByRole('button', { name: 'Ver como gráfico' })).toHaveAttribute('aria-expanded', 'true');

    await user.click(screen.getByRole('button', { name: 'Ver como gráfico' }));
    expect(screen.getByTestId('chart')).toBeInTheDocument();
  });

  it('without data: shows the state content and no toggle', () => {
    renderCard(false);
    expect(screen.getByText('vazio')).toBeInTheDocument();
    expect(screen.queryByRole('button')).not.toBeInTheDocument();
  });
});
