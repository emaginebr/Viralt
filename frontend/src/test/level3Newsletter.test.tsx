// T039 (US4, feature 009): newsletter — explicit consent (never pre-checked, refused locally),
// participant without e-mail, and the "Exportar newsletter (CSV)" button only with a type 4 task.
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import EntryMethodCard, { type EntryMethodCardProps } from '../Components/EntryMethodCard';
import ParticipantListPage from '../Pages/ParticipantListPage';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import type { EntryCompletionOutcome, EntryMethod, EntryMethodData } from '../types/campaignEntry';
import type { ClientInfo } from '../types/client';

vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>): string =>
    (options && 'email' in options ? `${key}|${String(options.email)}` : key);
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const T = ENTRY_ACTION_TYPE;

// --- Participant list mocks (stable references: they are effect dependencies) ---
const noop = vi.fn();
const clientMock = {
  clients: [] as ClientInfo[],
  selectedClient: null as ClientInfo | null,
  loading: false,
  error: null as string | null,
  listByCampaign: noop,
  getClientById: noop,
  getAnswers: vi.fn().mockResolvedValue({ sucesso: true, mensagem: null, erros: null, answers: [] }),
  disqualifyClient: noop,
  deleteClient: noop,
  listSubmissions: vi.fn().mockResolvedValue({ sucesso: true, mensagem: null, erros: null, submissions: [] }),
  getSubmissionFile: noop,
  approveSubmission: noop,
  rejectSubmission: noop,
  exportNewsletter: vi.fn(),
  loadClients: vi.fn().mockResolvedValue(undefined),
  setSelectedClient: noop,
  clearError: noop,
};
vi.mock('../hooks/useClient', () => ({ useClient: () => clientMock, default: () => clientMock }));

let tasks: EntryMethod[] = [];
const listEntryMethods = vi.fn(async () => ({ sucesso: true, mensagem: null, erros: null, entryMethods: tasks }));
const entryMock = { listEntryMethods };
vi.mock('../hooks/useCampaignEntry', () => ({ useCampaignEntry: () => entryMock, default: () => entryMock }));

const newsletter = (overrides: Partial<EntryMethodData> = {}): EntryMethodData => ({
  entryMethodId: 4,
  title: 'Assine nossa newsletter',
  description: null,
  points: 2,
  entryType: T.NEWSLETTER_SUBSCRIPTION,
  icon: null,
  url: null,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  sortOrder: 0,
  entryLabel: 'Quero receber novidades da Loja X por e-mail.',
  ...overrides,
});

const renderCard = (props: Partial<EntryMethodCardProps> = {}) =>
  render(<EntryMethodCard entry={newsletter()} state="available" joined mode="live" {...props} />);

describe('newsletter card', () => {
  it('uses the organizer text as the label of an unchecked box and refuses to send unchecked', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    renderCard({ onComplete, participantEmail: 'ana@example.com' });

    const box = screen.getByRole('checkbox', { name: 'Quero receber novidades da Loja X por e-mail.' });
    expect(box).not.toBeChecked();
    expect(box).toHaveAccessibleDescription(/entryMethod\.newsletter\.emailNote\|ana@example\.com/);

    await user.click(screen.getByRole('button', { name: /^entryMethod\.newsletter\.submit/ }));
    expect(onComplete).not.toHaveBeenCalled();
    expect(box).toHaveAttribute('aria-invalid', 'true');
    expect(document.getElementById('em-4-msg')).toHaveTextContent('entryMethod.errors.CONSENT_REQUIRED');
    expect(box).toHaveFocus();
  });

  it('sends consent: true once the box is checked', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn().mockResolvedValue({ ok: true } satisfies EntryCompletionOutcome);
    renderCard({ onComplete });

    await user.click(screen.getByRole('checkbox'));
    await user.click(screen.getByRole('button', { name: /^entryMethod\.newsletter\.submit/ }));
    expect(onComplete).toHaveBeenCalledWith(4, null, { consent: true });
  });

  it('participant without e-mail: EMAIL_REQUIRED turns the card into the explained blocked state', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn().mockResolvedValue({ ok: false, code: 'EMAIL_REQUIRED' } satisfies EntryCompletionOutcome);
    renderCard({ onComplete });

    expect(screen.getByText('entryMethod.newsletter.emailNoteNoValue')).toBeInTheDocument();
    await user.click(screen.getByRole('checkbox'));
    await user.click(screen.getByRole('button', { name: /^entryMethod\.newsletter\.submit/ }));

    await waitFor(() => expect(screen.queryByRole('checkbox')).not.toBeInTheDocument());
    const button = screen.getByRole('button', { name: /entryActions\.newsletterSubscription\.cta/ });
    expect(button).toHaveAttribute('aria-disabled', 'true');
    expect(button).toHaveAccessibleDescription('entryMethod.errors.EMAIL_REQUIRED');
  });

  it('done: "Você assinou a newsletter."', () => {
    renderCard({ state: 'done' });
    expect(screen.getByText('entryMethod.newsletter.done')).toBeInTheDocument();
  });
});

describe('participant list: newsletter export', () => {
  const task = (entryType: number): EntryMethod => ({
    entryId: 90 + entryType, campaignId: 12, entryType, title: 'Tarefa', entries: 1, daily: false, mandatory: false,
    unlockAfterPoints: 0, sortOrder: 0, targetUrl: null, icon: null,
  });

  const renderPage = () =>
    render(
      <MemoryRouter initialEntries={['/campaigns/12/participants']}>
        <ConfirmProvider>
          <Routes>
            <Route path="/campaigns/:campaignId/participants" element={<ParticipantListPage />} />
          </Routes>
        </ConfirmProvider>
      </MemoryRouter>,
    );

  it('shows "Exportar newsletter (CSV)" only when the campaign has a type 4 task', async () => {
    tasks = [task(T.VISIT_PAGE)];
    const { unmount } = renderPage();
    await waitFor(() => expect(listEntryMethods).toHaveBeenCalled());
    expect(screen.queryByRole('button', { name: 'participantList.exportNewsletter' })).not.toBeInTheDocument();
    unmount();

    tasks = [task(T.VISIT_PAGE), task(T.NEWSLETTER_SUBSCRIPTION)];
    renderPage();
    expect(await screen.findByRole('button', { name: 'participantList.exportNewsletter' })).toBeInTheDocument();
  });

  it('downloads newsletter-{campaignId}.csv through the authenticated call', async () => {
    const user = userEvent.setup();
    tasks = [task(T.NEWSLETTER_SUBSCRIPTION)];
    clientMock.exportNewsletter.mockResolvedValue({
      blob: new Blob(['﻿nome,email,consentimento\nAna,ana@example.com,Quero\n'], { type: 'text/csv' }),
      fileName: 'newsletter-12.csv',
    });
    Object.assign(URL, { createObjectURL: vi.fn().mockReturnValue('blob:csv'), revokeObjectURL: vi.fn() });
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    renderPage();

    await user.click(await screen.findByRole('button', { name: 'participantList.exportNewsletter' }));

    await waitFor(() => expect(clientMock.exportNewsletter).toHaveBeenCalledWith(12));
    await waitFor(() => expect(click).toHaveBeenCalled());
    expect((click.mock.instances[0] as unknown as HTMLAnchorElement).download).toBe('newsletter-12.csv');
    click.mockRestore();
  });
});
