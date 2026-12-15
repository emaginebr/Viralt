// Regression (found by the E2E of feature 020): the panel sent selectionMethod 0/1/2 while the API
// (WinnerService.DrawWinners) and `winners.selection_method` use 1 random, 2 leaderboard, 3 manual —
// "Aleatório" failed with 500 and "Ranking" drew at random.
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import WinnerSelectionPage from '../Pages/WinnerSelectionPage';

vi.mock('react-i18next', async () => {
  const translations = (await import('../../public/locales/pt/translation.json')).default as Record<string, unknown>;
  const t = (key: string, options?: Record<string, unknown>): string => {
    const value = key.split('.').reduce<unknown>(
      (node, part) => (node && typeof node === 'object' ? (node as Record<string, unknown>)[part] : undefined),
      translations,
    );
    const template = typeof value === 'string' ? value : key;
    return template.replace(/\{\{(\w+)\}\}/g, (m: string, n: string) => (options && n in options ? String(options[n]) : m));
  };
  return { useTranslation: () => ({ t, i18n: { language: 'pt' } }) };
});

const fixtures = vi.hoisted(() => ({
  drawWinners: vi.fn(async () => []),
  winners: [] as unknown[],
}));

vi.mock('../hooks/useWinner', () => {
  const hook = {
    winners: fixtures.winners,
    loading: false,
    error: null as string | null,
    loadWinners: vi.fn(async () => undefined),
    drawWinners: fixtures.drawWinners,
    notifyWinner: vi.fn(),
    notifyAllWinners: vi.fn(),
    clearError: vi.fn(),
  };
  return { useWinner: () => hook };
});
vi.mock('../hooks/useCampaignAccess', () => {
  const state = { access: { role: 'owner', canWrite: true, canViewPersonalData: true }, owner: null as { userId: number; name: string } | null, loading: false };
  return { useCampaignAccess: () => state, default: () => state };
});

const renderPage = () =>
  render(
    <MemoryRouter initialEntries={['/campaigns/7/winners']}>
      <Routes>
        <Route path="/campaigns/:campaignId/winners" element={<WinnerSelectionPage />} />
      </Routes>
    </MemoryRouter>,
  );

describe('WinnerSelectionPage — selection method values', () => {
  beforeEach(() => fixtures.drawWinners.mockClear());

  it('default "Aleatório" sends selectionMethod 1', async () => {
    renderPage();
    await userEvent.click(screen.getByRole('button', { name: 'Sortear vencedores' }));
    expect(fixtures.drawWinners).toHaveBeenCalledWith(7, { winnerCount: 1, selectionMethod: 1 });
  });

  it('"Ranking" sends selectionMethod 2', async () => {
    renderPage();
    await userEvent.selectOptions(screen.getByLabelText(/Método de seleção/), 'Ranking');
    await userEvent.click(screen.getByRole('button', { name: 'Sortear vencedores' }));
    expect(fixtures.drawWinners).toHaveBeenCalledWith(7, { winnerCount: 1, selectionMethod: 2 });
  });
});
