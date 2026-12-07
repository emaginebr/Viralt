// T042 (US5, feature 009): loyalty bonus — builder minimum (1–10, summary) and the public
// "Resgatar bônus" button, whose refusal is announced politely and never says how many campaigns.
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import EntryMethodCard, { type EntryMethodCardProps } from '../Components/EntryMethodCard';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import { validateEntryMethod } from '../Services/entryMethodValidation';
import { level3SummaryExtra } from '../Pages/CampaignBuilderPage/steps/entrySummary';
import type { EntryCompletionOutcome, EntryMethodData, EntryMethodFormItem } from '../types/campaignEntry';
import type { TFunction } from 'i18next';

vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const T = ENTRY_ACTION_TYPE;

const loyalty = (overrides: Partial<EntryMethodData> = {}): EntryMethodData => ({
  entryMethodId: 47,
  title: 'Ganhe pontos extras por voltar',
  description: null,
  points: 10,
  entryType: T.LOYALTY_BONUS,
  icon: null,
  url: null,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  sortOrder: 0,
  minPreviousCampaigns: 2,
  ...overrides,
});

const renderCard = (props: Partial<EntryMethodCardProps> = {}) =>
  render(<EntryMethodCard entry={loyalty()} state="available" joined mode="live" {...props} />);

const claim = (): HTMLElement => screen.getByRole('button', { name: /entryActions\.loyaltyBonus\.cta/ });

describe('loyalty bonus in the builder', () => {
  const item = (minPreviousCampaigns: number | null): EntryMethodFormItem => ({
    key: 'l', entryType: T.LOYALTY_BONUS, title: 'Volte', entries: 10, daily: false, mandatory: false,
    unlockAfterPoints: 0, targetUrl: '', minPreviousCampaigns,
  });

  it('accepts 1–10 previous campaigns and refuses empty or out of range', () => {
    expect(validateEntryMethod(item(1)).minPreviousCampaigns).toBeUndefined();
    expect(validateEntryMethod(item(10)).minPreviousCampaigns).toBeUndefined();
    expect(validateEntryMethod(item(0)).minPreviousCampaigns).toBe('minPreviousRange');
    expect(validateEntryMethod(item(11)).minPreviousCampaigns).toBe('minPreviousRange');
    expect(validateEntryMethod(item(null)).minPreviousCampaigns).toBe('minPreviousRange');
  });

  it('summarizes "Quem participou de N campanhas"', () => {
    const t = ((key: string, options?: { count?: number }) => `${key}:${options?.count}`) as unknown as TFunction;
    expect(level3SummaryExtra(item(3), t)).toEqual({ text: 'campaignBuilder.entries.summaryLoyalty:3', missing: false });
  });
});

describe('"Resgatar bônus" card', () => {
  it('credits through complete-entry (no form) and shows the intro without the organizer name', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn().mockResolvedValue({ ok: true } satisfies EntryCompletionOutcome);
    renderCard({ onComplete });

    expect(screen.getByText('entryMethod.loyalty.introNoName')).toBeInTheDocument();
    await user.click(claim());
    expect(onComplete).toHaveBeenCalledWith(47, null, {});
    await waitFor(() => expect(claim()).not.toHaveAttribute('aria-busy'));
  });

  it('LOYALTY_NOT_ELIGIBLE: blocked button and a polite note without numbers', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn().mockResolvedValue({ ok: false, code: 'LOYALTY_NOT_ELIGIBLE' } satisfies EntryCompletionOutcome);
    renderCard({ onComplete });

    await user.click(claim());

    const message = document.getElementById('em-47-msg') as HTMLElement;
    await waitFor(() => expect(message).toHaveTextContent('entryMethod.errors.LOYALTY_NOT_ELIGIBLE'));
    expect(message).toHaveAttribute('aria-live', 'polite');
    expect(message.textContent).not.toMatch(/\d/);
    expect(claim()).toHaveAttribute('aria-disabled', 'true');

    // Trying again does nothing until the page is reloaded.
    await user.click(claim());
    expect(onComplete).toHaveBeenCalledTimes(1);
  });

  it('EMAIL_REQUIRED: the explained "no e-mail" state', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn().mockResolvedValue({ ok: false, code: 'EMAIL_REQUIRED' } satisfies EntryCompletionOutcome);
    renderCard({ onComplete });

    await user.click(claim());

    await waitFor(() => expect(screen.getByText('entryMethod.errors.EMAIL_REQUIRED')).toBeInTheDocument());
    expect(claim()).toHaveAttribute('aria-disabled', 'true');
  });

  it('preview: the button is shown and nothing is called', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    renderCard({ mode: 'preview', joined: false, onComplete });

    await user.click(claim());
    expect(onComplete).not.toHaveBeenCalled();
  });
});
