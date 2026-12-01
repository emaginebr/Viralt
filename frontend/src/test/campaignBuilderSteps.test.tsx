// T044 (US3): campaign builder in 7 steps, optional steps and the review pendencies.
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import CampaignBuilderPage from '../Pages/CampaignBuilderPage';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';
import { getReviewPendings, DEFAULT_BASIC } from '../Pages/CampaignBuilderPage/formState';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';

// react-i18next: t() returns the key.
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

// The builder's data hooks: no request is made while the steps are filled in.
const mocks = vi.hoisted(() => ({
  campaign: {
    getCampaignById: vi.fn(),
    insertCampaign: vi.fn(),
    updateCampaign: vi.fn(),
  },
  prize: {
    loadPrizesByCampaign: vi.fn(),
    prizes: [] as never[],
    insertPrize: vi.fn(),
    updatePrize: vi.fn(),
    deletePrize: vi.fn(),
  },
  entry: {
    insertEntryMethod: vi.fn(),
    updateEntryMethod: vi.fn(),
    reorderEntryMethods: vi.fn(),
    deleteEntryMethod: vi.fn(),
  },
}));

vi.mock('../hooks/useCampaign', () => ({ useCampaign: () => mocks.campaign }));
vi.mock('../hooks/usePrize', () => ({ usePrize: () => mocks.prize }));
vi.mock('../hooks/useCampaignEntry', () => ({ useCampaignEntry: () => mocks.entry }));

const STEPS = ['basic', 'entries', 'prizes', 'login', 'appearance', 'settings', 'review'];
const OPTIONAL = ['login', 'appearance', 'settings'];

const renderBuilder = () =>
  render(
    <MemoryRouter initialEntries={['/campaigns/new']}>
      <ConfirmProvider>
        <Routes>
          <Route path="/campaigns/new" element={<CampaignBuilderPage />} />
        </Routes>
      </ConfirmProvider>
    </MemoryRouter>,
  );

/** Step id shown by a tab (its label is the i18n key `campaignBuilder.steps.<id>`). */
const stepOf = (tab: HTMLElement): string | undefined =>
  STEPS.find((id) => tab.textContent?.includes(`campaignBuilder.steps.${id}`));

const selectedStep = (): string | undefined =>
  stepOf(screen.getAllByRole('tab').find((tab) => tab.getAttribute('aria-selected') === 'true')!);

describe('CampaignBuilderPage steps', () => {
  it('shows the 7 steps in order', () => {
    renderBuilder();
    expect(screen.getAllByRole('tab').map(stepOf)).toEqual(STEPS);
    expect(selectedStep()).toBe('basic');
  });

  it('marks login, appearance and settings as optional (part of the accessible name)', () => {
    renderBuilder();
    for (const tab of screen.getAllByRole('tab')) {
      const id = stepOf(tab)!;
      if (OPTIONAL.includes(id)) {
        expect(tab).toHaveAccessibleName(/campaignBuilder\.optional/);
      } else {
        expect(tab).not.toHaveAccessibleName(/campaignBuilder\.optional/);
      }
    }
  });

  it('"Próximo" is never blocked: an empty campaign reaches the review, which lists the pendencies', async () => {
    const user = userEvent.setup();
    renderBuilder();

    for (const expected of STEPS.slice(1)) {
      await user.click(screen.getByRole('button', { name: 'campaignBuilder.nextStep' }));
      expect(selectedStep()).toBe(expected);
    }

    const pendings = screen.getByRole('alert');
    expect(within(pendings).getByText('campaignBuilder.review.pendingTitle')).toBeInTheDocument();
    expect(within(pendings).getByRole('button', { name: 'campaignBuilder.review.pending.title' })).toBeInTheDocument();
    expect(within(pendings).getByRole('button', { name: 'campaignBuilder.review.pending.prizesMissing' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'campaignBuilder.publish' })).toBeDisabled();

    // Each pendency is a link to the step that fixes it.
    await user.click(within(pendings).getByRole('button', { name: 'campaignBuilder.review.pending.entriesMissing' }));
    await waitFor(() => expect(selectedStep()).toBe('entries'));
    expect(screen.getByRole('button', { name: 'campaignBuilder.entries.add' })).toBeInTheDocument();
  });

  it('the review has one summary per step, each with "Editar"', async () => {
    const user = userEvent.setup();
    renderBuilder();
    for (let i = 1; i < STEPS.length; i += 1) {
      await user.click(screen.getByRole('button', { name: 'campaignBuilder.nextStep' }));
    }

    const editButtons = screen.getAllByRole('button', { name: 'campaignBuilder.review.editNamed' });
    expect(editButtons).toHaveLength(6);

    await user.click(editButtons[3]);
    await waitFor(() => expect(selectedStep()).toBe('login'));
  });

  it('login step: name and e-mail required by default, no e-mail verification', async () => {
    const user = userEvent.setup();
    renderBuilder();
    for (let i = 0; i < 3; i += 1) {
      await user.click(screen.getByRole('button', { name: 'campaignBuilder.nextStep' }));
    }
    expect(selectedStep()).toBe('login');

    expect(screen.getByRole('checkbox', { name: /campaignBuilder\.login\.nameRequired/ })).toBeChecked();
    expect(screen.getByRole('checkbox', { name: /campaignBuilder\.login\.emailRequired/ })).toBeChecked();
    expect(screen.getByRole('checkbox', { name: /campaignBuilder\.login\.phoneRequired/ })).not.toBeChecked();
    expect(screen.getByRole('checkbox', { name: /campaignBuilder\.settings\.requireEmailVerification/ })).not.toBeChecked();
    expect(screen.getByText('campaignBuilder.login.optionalNote')).toBeInTheDocument();

    // The verification moved out of "Configurações".
    for (let i = 0; i < 2; i += 1) {
      await user.click(screen.getByRole('button', { name: 'campaignBuilder.nextStep' }));
    }
    expect(selectedStep()).toBe('settings');
    expect(screen.queryByRole('checkbox', { name: /requireEmailVerification/ })).not.toBeInTheDocument();
  });

  it('shows the "Ver preview" button in the step footer in the narrow band (container < 896 px)', () => {
    renderBuilder();
    expect(screen.getByRole('button', { name: 'campaignBuilder.preview.open' })).toBeInTheDocument();
  });
});

describe('getReviewPendings', () => {
  const visitPage = {
    key: 'a',
    entryType: ENTRY_ACTION_TYPE.VISIT_PAGE,
    title: 'Visite',
    entries: 1,
    daily: false,
    mandatory: false,
    unlockAfterPoints: 0,
    targetUrl: 'https://example.com',
  };
  const prize = { key: 1, title: 'Café', description: '', image: '', quantity: 1, prizeType: 0, couponCode: '', sortOrder: 1 };

  it('blocks on empty title, no task, invalid task and (draw only) no prize', () => {
    expect(getReviewPendings({ basic: DEFAULT_BASIC, entryItems: [], prizeItems: [] }).map((p) => p.key))
      .toEqual(['title', 'entriesMissing', 'prizesMissing']);
    expect(getReviewPendings({
      basic: { ...DEFAULT_BASIC, title: 'Café' },
      entryItems: [{ ...visitPage, targetUrl: 'nope' }],
      prizeItems: [prize],
    }).map((p) => p.key)).toEqual(['entriesInvalid']);
    // Leaderboard (2) does not need a prize.
    expect(getReviewPendings({ basic: { ...DEFAULT_BASIC, title: 'Café', entryType: 2 }, entryItems: [visitPage], prizeItems: [] }))
      .toEqual([]);
  });
});
