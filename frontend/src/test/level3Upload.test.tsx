// T027 (US2, feature 009): moderated submissions — states pending/rejected, the upload form
// (local type/size check, sending, errors) and the "Envios" panel (approve, reject with reason,
// filter, private viewer through a Blob URL).
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import EntryMethodCard, { type EntryMethodCardProps } from '../Components/EntryMethodCard';
import SubmissionsPanel from '../Pages/ParticipantListPage/SubmissionsPanel';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import { ApiError } from '../Services/apiHelpers';
import { getEntryMethodState, hasPendingMandatory } from '../Services/entryMethodState';
import { checkSubmissionFile, SUBMISSION_MAX_BYTES } from '../Components/EntryMethodCard/UploadForm';
import type { EntryCompletionOutcome, EntryMethodData } from '../types/campaignEntry';
import type { EntrySubmissionInfo } from '../types/client';

vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>): string =>
    (options && 'reason' in options ? `${key}|${String(options.reason)}` : key);
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const clientMock = {
  approveSubmission: vi.fn(),
  rejectSubmission: vi.fn(),
  getSubmissionFile: vi.fn(),
};
vi.mock('../hooks/useClient', () => ({
  useClient: () => clientMock,
  default: () => clientMock,
}));

vi.mock('sonner', async (importOriginal) => ({
  ...(await importOriginal<typeof import('sonner')>()),
  toast: { success: vi.fn(), error: vi.fn(), info: vi.fn(), warning: vi.fn() },
}));

const T = ENTRY_ACTION_TYPE;
const NOW = Date.parse('2026-12-06T15:00:00Z');

const uploadEntry = (overrides: Partial<EntryMethodData> = {}): EntryMethodData => ({
  entryMethodId: 5,
  title: 'Foto com o produto',
  description: null,
  points: 5,
  entryType: T.UPLOAD_FILE,
  icon: null,
  url: null,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  sortOrder: 0,
  instructions: 'Envie uma foto sua com o produto.',
  entryLabel: null,
  ...overrides,
});

const file = (name: string, type: string, size = 1024): File => {
  const value = new File(['x'], name, { type });
  Object.defineProperty(value, 'size', { value: size });
  return value;
};

describe('moderated states (R2)', () => {
  const stateOf = (rows: Array<{ status: number; rejectionReason?: string | null }>, open = true) => getEntryMethodState({
    entry: { entryMethodId: 5, daily: false, mandatory: false, unlockAfterPoints: 0, entryType: T.UPLOAD_FILE },
    completions: rows.map((row, index) => ({ entryMethodId: 5, completedAt: `2026-12-0${index + 1}T10:00:00`, ...row })),
    totalPoints: 0,
    hasPendingMandatory: false,
    campaignOpen: open,
    timezone: 'America/Sao_Paulo',
    now: NOW,
  }).state;

  it('pending (2) → "pending", also with the campaign closed', () => {
    expect(stateOf([{ status: 2 }])).toBe('pending');
    expect(stateOf([{ status: 2 }], false)).toBe('pending');
  });

  it('rejected (3) → "rejected"; a later approval → "done"; rejected rows count for nothing', () => {
    expect(stateOf([{ status: 3, rejectionReason: 'Ilegível' }])).toBe('rejected');
    expect(stateOf([{ status: 3 }, { status: 1 }])).toBe('done');
    expect(stateOf([{ status: 3 }, { status: 2 }])).toBe('pending');
  });

  it('a pending submission counts for "obrigatória primeiro"; a rejected one does not', () => {
    const entries = [{ entryMethodId: 5, mandatory: true, entryType: T.UPLOAD_FILE }];
    expect(hasPendingMandatory(entries, [{ entryMethodId: 5, completedAt: null, status: 2 }])).toBe(false);
    expect(hasPendingMandatory(entries, [{ entryMethodId: 5, completedAt: null, status: 3 }])).toBe(true);
  });
});

describe('upload card', () => {
  const renderCard = (props: Partial<EntryMethodCardProps> = {}) =>
    render(<EntryMethodCard entry={uploadEntry()} state="available" joined mode="live" {...props} />);

  const fileField = (): HTMLInputElement => screen.getByLabelText('entryMethod.upload.fileLabel') as HTMLInputElement;
  const submit = (): HTMLElement => screen.getByRole('button', { name: /^entryMethod\.upload\.submit/ });
  const message = (): HTMLElement => document.getElementById('em-5-msg') as HTMLElement;

  it('checks the file locally: type and the 10 MB limit', () => {
    expect(checkSubmissionFile(file('a.jpg', 'image/jpeg'))).toBeNull();
    expect(checkSubmissionFile(file('a.pdf', 'application/pdf'))).toBeNull();
    expect(checkSubmissionFile(file('a.exe', 'application/x-msdownload'))).toBe('INVALID_FILE_TYPE');
    expect(checkSubmissionFile(file('a.png', 'image/png', SUBMISSION_MAX_BYTES + 1))).toBe('FILE_TOO_LARGE');
  });

  it('shows the instructions, the accepted types and sends nothing without a file', async () => {
    const user = userEvent.setup();
    const onSubmitFile = vi.fn();
    renderCard({ onSubmitFile });

    expect(screen.getByText('Envie uma foto sua com o produto.')).toBeInTheDocument();
    expect(fileField()).toHaveAttribute('accept', 'image/jpeg,image/png,image/webp,image/gif,application/pdf');
    await user.click(submit());

    expect(onSubmitFile).not.toHaveBeenCalled();
    expect(message()).toHaveAttribute('aria-live', 'assertive');
    expect(message()).toHaveTextContent('entryMethod.errors.FILE_REQUIRED');
    expect(fileField()).toHaveAttribute('aria-invalid', 'true');
  });

  it('refuses a too large file before sending', async () => {
    const user = userEvent.setup();
    const onSubmitFile = vi.fn();
    renderCard({ onSubmitFile });

    await user.upload(fileField(), file('big.png', 'image/png', SUBMISSION_MAX_BYTES + 10));
    expect(message()).toHaveTextContent('entryMethod.errors.FILE_TOO_LARGE_size');
    await user.click(submit());
    expect(onSubmitFile).not.toHaveBeenCalled();
  });

  it('sends the chosen file and the order number (purchase)', async () => {
    const user = userEvent.setup();
    const onSubmitFile = vi.fn().mockResolvedValue({ ok: true } satisfies EntryCompletionOutcome);
    renderCard({
      entry: uploadEntry({ entryType: T.MANUAL_PURCHASE, instructions: null, entryLabel: 'Número do pedido' }),
      onSubmitFile,
    });

    const chosen = file('nota.pdf', 'application/pdf');
    await user.upload(screen.getByLabelText('entryMethod.purchase.fileLabel'), chosen);
    await user.type(screen.getByLabelText('entryMethod.purchase.orderOptional'), 'PED-42');
    await user.click(submit());

    expect(onSubmitFile).toHaveBeenCalledWith(5, { file: chosen, orderNumber: 'PED-42' });
  });

  it('shows the server refusal and the rate limit in the live region', async () => {
    const user = userEvent.setup();
    const onSubmitFile = vi.fn()
      .mockResolvedValueOnce({ ok: false, code: 'INVALID_FILE_TYPE' } satisfies EntryCompletionOutcome)
      .mockRejectedValueOnce(new ApiError(429, 'Too many requests'));
    renderCard({ onSubmitFile });

    await user.upload(fileField(), file('foto.jpg', 'image/jpeg'));
    await user.click(submit());
    await waitFor(() => expect(message()).toHaveTextContent('entryMethod.errors.INVALID_FILE_TYPE'));

    await user.click(submit());
    await waitFor(() => expect(message()).toHaveTextContent('entryMethod.errors.rateLimited'));
  });

  it('"Em análise": blocked button and the note, no form', () => {
    renderCard({ state: 'pending', completions: [{ entryMethodId: 5, completedAt: '2026-12-06T18:02:00', status: 2 }] });

    expect(screen.queryByLabelText('entryMethod.upload.fileLabel')).not.toBeInTheDocument();
    const button = screen.getByRole('button', { name: /entryMethod\.state\.pending/ });
    expect(button).toHaveAttribute('aria-disabled', 'true');
    expect(button).toHaveAccessibleDescription(/entryMethod\.upload\.pendingNote/);
  });

  it('"Recusado": the reason (plain text) above the form, which comes back as "Enviar de novo"', () => {
    renderCard({
      state: 'rejected',
      completions: [{ entryMethodId: 5, completedAt: '2026-12-05T10:00:00', status: 3, rejectionReason: '<b>Foto</b> ilegível.' }],
    });

    expect(screen.getByText('entryMethod.state.rejected|<b>Foto</b> ilegível.')).toBeInTheDocument();
    expect(document.querySelector('b')).toBeNull();
    expect(fileField()).toHaveAccessibleDescription(/entryMethod\.state\.rejected/);
    expect(screen.getByRole('button', { name: /^entryMethod\.upload\.resubmit/ })).toBeInTheDocument();
  });

  it('approved: done with the approval text', () => {
    renderCard({ state: 'done', completions: [{ entryMethodId: 5, completedAt: '2026-12-05T10:00:00', status: 1 }] });
    expect(screen.getByText('entryMethod.upload.approved')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /entryMethod\.state\.done/ })).toBeInTheDocument();
  });
});

describe('SubmissionsPanel', () => {
  const submission = (overrides: Partial<EntrySubmissionInfo> = {}): EntrySubmissionInfo => ({
    clientEntryId: 1,
    clientId: 7,
    clientName: 'Ana Souza',
    clientEmail: 'ana@example.com',
    entryId: 5,
    entryType: T.UPLOAD_FILE,
    entryTitle: 'Foto com o produto',
    status: 2,
    orderNumber: null,
    fileContentType: 'image/jpeg',
    submittedAt: '2026-12-06T15:02:00',
    reviewedAt: null,
    rejectionReason: null,
    ...overrides,
  });

  const renderPanel = (list: EntrySubmissionInfo[], extra: { onUpdate?: ReturnType<typeof vi.fn>; onReload?: ReturnType<typeof vi.fn> } = {}) => {
    const onUpdate = extra.onUpdate ?? vi.fn();
    const onReload = extra.onReload ?? vi.fn();
    const announce = vi.fn();
    render(
      <SubmissionsPanel
        submissions={list}
        status="ready"
        onRetry={vi.fn()}
        taskPoints={new Map([[5, 5]])}
        onUpdate={onUpdate}
        onReload={onReload}
        announce={announce}
      />,
    );
    return { onUpdate, onReload, announce };
  };

  beforeEach(() => {
    clientMock.approveSubmission.mockReset();
    clientMock.rejectSubmission.mockReset();
    clientMock.getSubmissionFile.mockReset();
  });

  it('filters by status (pending by default) with the counts in text', async () => {
    const user = userEvent.setup();
    renderPanel([
      submission(),
      submission({ clientEntryId: 2, clientName: 'Bruno', status: 1, entriesEarned: 5 }),
      submission({ clientEntryId: 3, clientName: 'Carla', status: 3, rejectionReason: 'Ilegível' }),
    ]);

    const list = screen.getByRole('list', { name: 'participantList.submissions.listLabel' });
    expect(within(list).getAllByRole('article')).toHaveLength(1);
    expect(within(list).getByText(/Ana Souza/)).toBeInTheDocument();

    await user.click(screen.getByLabelText('participantList.submissions.filter.rejected'));
    expect(screen.getByText('Ilegível')).toBeInTheDocument();

    await user.click(screen.getByLabelText('participantList.submissions.filter.all'));
    expect(within(screen.getByRole('list', { name: 'participantList.submissions.listLabel' })).getAllByRole('article')).toHaveLength(3);
  });

  it('approves without confirmation and announces it', async () => {
    const user = userEvent.setup();
    clientMock.approveSubmission.mockResolvedValue({ sucesso: true, mensagem: 'ok', erros: null });
    const { onUpdate, announce } = renderPanel([submission()]);

    await user.click(screen.getByRole('button', { name: 'participantList.submissions.approveName' }));

    expect(clientMock.approveSubmission).toHaveBeenCalledWith(1);
    await waitFor(() => expect(onUpdate).toHaveBeenCalledWith(1, expect.objectContaining({ status: 1, entriesEarned: 5 })));
    expect(announce).toHaveBeenCalledWith('participantList.submissions.approvedAnnounce');
  });

  it('rejects with a reason typed in the modal (focus starts in the reason)', async () => {
    const user = userEvent.setup();
    clientMock.rejectSubmission.mockResolvedValue({ sucesso: true, mensagem: 'ok', erros: null });
    const { onUpdate } = renderPanel([submission()]);

    await user.click(screen.getByRole('button', { name: 'participantList.submissions.rejectName' }));
    const dialog = await screen.findByRole('dialog');
    const reason = within(dialog).getByLabelText('participantList.submissions.rejectReason');
    await waitFor(() => expect(reason).toHaveFocus());
    await user.type(reason, '  A foto está ilegível.  ');
    await user.click(within(dialog).getByRole('button', { name: /participantList\.submissions\.rejectConfirm/ }));

    expect(clientMock.rejectSubmission).toHaveBeenCalledWith(1, 'A foto está ilegível.');
    await waitFor(() => expect(onUpdate).toHaveBeenCalledWith(1, expect.objectContaining({
      status: 3, rejectionReason: 'A foto está ilegível.',
    })));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  });

  it('409 SUBMISSION_ALREADY_REVIEWED reloads the list', async () => {
    const user = userEvent.setup();
    clientMock.approveSubmission.mockRejectedValue(new ApiError(409, 'Já decidido', null, 'SUBMISSION_ALREADY_REVIEWED'));
    const { onReload, onUpdate } = renderPanel([submission()]);

    await user.click(screen.getByRole('button', { name: 'participantList.submissions.approveName' }));

    await waitFor(() => expect(onReload).toHaveBeenCalled());
    expect(onUpdate).not.toHaveBeenCalled();
  });

  it('loads the image through a Blob URL and revokes it when hidden', async () => {
    const user = userEvent.setup();
    const createObjectURL = vi.fn().mockReturnValue('blob:viralt/1');
    const revokeObjectURL = vi.fn();
    Object.assign(URL, { createObjectURL, revokeObjectURL });
    clientMock.getSubmissionFile.mockResolvedValue(new Blob(['x'], { type: 'image/jpeg' }));
    renderPanel([submission()]);

    const view = screen.getByRole('button', { name: /participantList\.submissions\.viewImage/ });
    expect(view).toHaveAttribute('aria-expanded', 'false');
    await user.click(view);

    const image = await screen.findByRole('img', { name: 'participantList.submissions.imageAlt' });
    expect(image).toHaveAttribute('src', 'blob:viralt/1');
    expect(clientMock.getSubmissionFile).toHaveBeenCalledWith(1);

    await user.click(screen.getByRole('button', { name: /participantList\.submissions\.hideImage/ }));
    expect(revokeObjectURL).toHaveBeenCalledWith('blob:viralt/1');
  });
});
