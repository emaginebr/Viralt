// T017 / T023 / T027 (feature 011): public Instagram cards — every action (57 included) has the same
// flow: "Abrir no Instagram" in a new tab, then "Já fiz" (complete-entry, points right away). No
// proof form, no @ field, no text about checking. The moderation list keeps only upload/purchase.
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import EntryMethodCard, { type EntryMethodCardProps } from '../Components/EntryMethodCard';
import SubmissionsPanel from '../Pages/ParticipantListPage/SubmissionsPanel';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import type { EntryCompletionOutcome, EntryMethodData } from '../types/campaignEntry';
import type { EntrySubmissionInfo } from '../types/client';

// t(): the key, plus the params (`key(name=value)`).
vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>): string => {
    const parts = Object.entries(options ?? {})
      .filter(([name]) => name !== 'defaultValue')
      .map(([name, value]) => `${name}=${String(value)}`);
    return parts.length > 0 ? `${key}(${parts.join(',')})` : key;
  };
  return { useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }) };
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

const T = ENTRY_ACTION_TYPE;
const POST = 'https://www.instagram.com/p/C1a2B3c4D5e/';

const ALL_INSTAGRAM = [
  T.INSTAGRAM_FOLLOW, T.INSTAGRAM_VISIT_PROFILE, T.INSTAGRAM_LIKE, T.INSTAGRAM_COMMENT,
  T.INSTAGRAM_TAG_FRIENDS, T.INSTAGRAM_SHARE, T.INSTAGRAM_PUBLISH_POST,
];

/** Keys / words of the removed proof flow and of any "how it is checked" text. */
const FORBIDDEN = /instagram\.proof|instagram\.verification|Comprovante|Confiança|Como conferir|PROOF_REQUIRED|INSTAGRAM_HANDLE/;

const igEntry = (entryType: number, overrides: Partial<EntryMethodData> = {}): EntryMethodData => ({
  entryMethodId: 7,
  title: 'Tarefa do Instagram',
  description: null,
  points: 3,
  entryType,
  icon: null,
  url: entryType === T.INSTAGRAM_FOLLOW || entryType === T.INSTAGRAM_VISIT_PROFILE
    ? 'https://www.instagram.com/suamarca/'
    : entryType === T.INSTAGRAM_PUBLISH_POST ? null : POST,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  sortOrder: 0,
  entryLabel: entryType === T.INSTAGRAM_PUBLISH_POST ? '#suamarca #promo' : null,
  instructions: null,
  minMentions: entryType === T.INSTAGRAM_TAG_FRIENDS ? 2 : null,
  ...overrides,
});

const renderCard = (props: Partial<EntryMethodCardProps> & { entry: EntryMethodData }) =>
  render(<EntryMethodCard state="available" joined mode="live" {...props} />);

describe('Instagram cards (T016)', () => {
  it('follow: "O que fazer" with the @, "Abrir no Instagram" in a new tab and "Já fiz" completes', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn().mockResolvedValue({ ok: true } satisfies EntryCompletionOutcome);
    renderCard({ entry: igEntry(T.INSTAGRAM_FOLLOW), onComplete });

    const ask = document.getElementById('em-7-ask') as HTMLElement;
    expect(ask).toHaveTextContent('instagram.ask');
    expect(within(ask).getByText('@suamarca')).toBeInTheDocument();

    const open = screen.getByRole('link', { name: /^instagram\.open/ });
    expect(open).toHaveAttribute('href', 'https://www.instagram.com/suamarca/');
    expect(open).toHaveAttribute('target', '_blank');
    expect(open).toHaveAttribute('rel', 'noopener noreferrer');
    expect(open).toHaveAccessibleName(/instagram\.openTargetProfile\(handle=@suamarca\)/);

    const done = screen.getByRole('button', { name: /^instagram\.trust\.done/ });
    expect(done.getAttribute('aria-describedby')).toContain('em-7-ask');
    await user.click(done);
    expect(onComplete).toHaveBeenCalledWith(7);
    // The page is never opened by the button (the link does it).
    expect(screen.queryByRole('form')).not.toBeInTheDocument();
  });

  it('tag friends: "Comentar marcando 2 amigos"', () => {
    renderCard({ entry: igEntry(T.INSTAGRAM_TAG_FRIENDS) });
    expect(document.getElementById('em-7-ask')).toHaveTextContent('instagram.friends(count=2)');
  });

  it('comment with keyword: "Use a palavra" and a copy button', () => {
    renderCard({ entry: igEntry(T.INSTAGRAM_COMMENT, { entryLabel: 'eu quero' }) });
    const ask = document.getElementById('em-7-ask') as HTMLElement;
    expect(within(ask).getByText('eu quero')).toBeInTheDocument();
    expect(within(ask).getByRole('button', { name: /instagram\.copy.*instagram\.copyKeyword/ })).toBeInTheDocument();
  });

  it('not registered: the CTA names the action and asks to join first', async () => {
    const user = userEvent.setup();
    const onJoinFirst = vi.fn();
    renderCard({ entry: igEntry(T.INSTAGRAM_FOLLOW), joined: false, onJoinFirst });

    expect(screen.queryByRole('link', { name: /^instagram\.open/ })).not.toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: /entryActions\.instagramFollow\.cta\(handle=@suamarca\)/ }));
    expect(onJoinFirst).toHaveBeenCalled();
  });

  it('daily visit done today: "Volte amanhã para visitar @marca de novo"', () => {
    renderCard({ entry: igEntry(T.INSTAGRAM_VISIT_PROFILE, { daily: true }), state: 'doneToday' });
    expect(screen.getByText('instagram.daily.comeBack.visit(handle=@suamarca)')).toBeInTheDocument();
  });

  it('done: no recap text about approval', () => {
    renderCard({ entry: igEntry(T.INSTAGRAM_FOLLOW), state: 'done' });
    expect(document.getElementById('em-7-ask')).not.toBeInTheDocument();
    expect(document.body.textContent ?? '').not.toMatch(FORBIDDEN);
  });
});

describe('publish post (57): the same "Já fiz" flow', () => {
  it('shows what to publish (hashtags + mention, with "Copiar"), then "Já fiz" calls complete-entry', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn().mockResolvedValue({ ok: true } satisfies EntryCompletionOutcome);
    const onSubmitFile = vi.fn();
    renderCard({
      entry: igEntry(T.INSTAGRAM_PUBLISH_POST, { url: 'https://www.instagram.com/loja/' }),
      onComplete,
      onSubmitFile,
    });

    const ask = document.getElementById('em-7-ask') as HTMLElement;
    expect(within(ask).getByText('#suamarca #promo')).toBeInTheDocument();
    expect(within(ask).getByRole('button', { name: /instagram\.copy.*instagram\.copyHashtags/ })).toBeInTheDocument();
    expect(within(ask).getByText('@loja')).toBeInTheDocument();

    expect(screen.getByText('instagram.trust.step1.instagramPublishPost(count=2)')).toBeInTheDocument();
    const open = screen.getByRole('link', { name: /^instagram\.open/ });
    expect(open).toHaveAttribute('href', 'https://www.instagram.com/');
    expect(open).toHaveAttribute('target', '_blank');
    expect(open).toHaveAccessibleName(/instagram\.openTargetHome/);

    await user.click(screen.getByRole('button', { name: /^instagram\.trust\.done/ }));
    expect(onComplete).toHaveBeenCalledWith(7);
    expect(onSubmitFile).not.toHaveBeenCalled();
  });

  it('without hashtags: "Publicar marcando @loja"', () => {
    renderCard({ entry: igEntry(T.INSTAGRAM_PUBLISH_POST, { entryLabel: null, url: 'https://www.instagram.com/loja/' }) });
    expect(document.getElementById('em-7-ask')).toHaveTextContent('entryActions.instagramPublishPost.ctaMention');
    expect(screen.getByRole('button', { name: /^instagram\.trust\.done/ })).toBeInTheDocument();
  });

  it('daily, done today: "Volte amanhã para publicar outro post"', () => {
    renderCard({ entry: igEntry(T.INSTAGRAM_PUBLISH_POST, { daily: true }), state: 'doneToday' });
    expect(screen.getByText('instagram.daily.comeBack.publish')).toBeInTheDocument();
  });
});

describe('no proof form in any Instagram action', () => {
  it.each(ALL_INSTAGRAM)('type %i: "Já fiz", no @ field, no link/file inputs, no text about checking', (type) => {
    renderCard({ entry: igEntry(type) });

    expect(screen.getByRole('button', { name: /^instagram\.trust\.done/ })).toBeInTheDocument();
    expect(screen.queryByRole('textbox')).not.toBeInTheDocument();
    expect(document.querySelector('input[type="file"]')).toBeNull();
    expect(document.querySelector('form')).toBeNull();
    expect(document.body.textContent ?? '').not.toMatch(FORBIDDEN);
  });

  it.each(ALL_INSTAGRAM)('type %i in the preview: the same two steps, inert', async (type) => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    renderCard({ entry: igEntry(type), mode: 'preview', joined: false, onComplete });

    await user.click(screen.getByRole('button', { name: /^instagram\.trust\.done/ }));
    expect(onComplete).not.toHaveBeenCalled();
    expect(document.querySelector('input[type="file"]')).toBeNull();
  });
});

describe('moderation list (upload / purchase only)', () => {
  const submission = (overrides: Partial<EntrySubmissionInfo> = {}): EntrySubmissionInfo => ({
    clientEntryId: 91,
    clientId: 7,
    clientName: 'Ana',
    clientEmail: 'ana@example.com',
    entryId: 5,
    entryType: T.UPLOAD_FILE,
    entryTitle: 'Envie sua foto',
    status: 2,
    orderNumber: null,
    fileContentType: 'image/png',
    submittedAt: '2026-12-07T15:02:00',
    reviewedAt: null,
    rejectionReason: null,
    ...overrides,
  });

  const renderPanel = (list: EntrySubmissionInfo[]) => {
    const announce = vi.fn();
    render(
      <SubmissionsPanel
        submissions={list}
        status="ready"
        onRetry={vi.fn()}
        taskPoints={new Map([[5, 4]])}
        onUpdate={vi.fn()}
        onReload={vi.fn()}
        announce={announce}
      />,
    );
    return { announce };
  };

  beforeEach(() => {
    clientMock.approveSubmission.mockReset();
    clientMock.getSubmissionFile.mockReset();
  });

  it('an upload shows the file and the decisions, nothing of Instagram (@, "O que foi pedido")', () => {
    renderPanel([submission()]);
    const article = screen.getByRole('article');

    expect(within(article).getByRole('button', { name: /participantList\.submissions\.viewImage/ })).toBeInTheDocument();
    expect(within(article).getByRole('button', { name: /participantList\.submissions\.approveName/ })).toBeInTheDocument();
    expect(article.textContent ?? '').not.toMatch(/participantList\.submissions\.ig|instagram/i);
  });

  it('approves with the generic names and announcement', async () => {
    const user = userEvent.setup();
    clientMock.approveSubmission.mockResolvedValue({ sucesso: true, mensagem: 'ok', erros: null });
    const { announce } = renderPanel([submission()]);

    await user.click(screen.getByRole('button', { name: /participantList\.submissions\.approveName/ }));
    expect(clientMock.approveSubmission).toHaveBeenCalledWith(91);
    await waitFor(() => expect(announce).toHaveBeenCalledWith(expect.stringContaining('participantList.submissions.approvedAnnounce')));
  });
});
