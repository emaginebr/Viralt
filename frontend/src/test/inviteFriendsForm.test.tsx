// T028 (US3, feature 010): "Convidar amigos por e-mail" card — add/remove fields (never more than
// 5 nor than the invites left), local checks, mixed result per e-mail (only INVALID_EMAIL and
// SEND_FAILED go back to the fields, focus on "Resultado do envio"), limit and the masked list;
// builder: "Convites que pontuam", the 50 warning and the Login step lock.
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import EntryMethodCard, { type EntryMethodCardProps } from '../Components/EntryMethodCard';
import { validateInviteEmails } from '../Components/EntryMethodCard/InviteFriendsForm';
import EntryKindFields from '../Pages/CampaignBuilderPage/steps/EntryKindFields';
import LoginStep from '../Pages/CampaignBuilderPage/steps/LoginStep';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import type { EntryCompletionInput } from '../Services/entryMethodState';
import type { EmailInviteOutcome, EntryMethodData, EntryMethodFormItem } from '../types/campaignEntry';

vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>): string => {
    const parts = Object.entries(options ?? {})
      .filter(([name]) => name !== 'defaultValue')
      .map(([name, value]) => `${name}=${String(value)}`);
    return parts.length > 0 ? `${key}(${parts.join(',')})` : key;
  };
  return { useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }) };
});

const T = ENTRY_ACTION_TYPE;
const P = 'entryMethod.emailInvite';

const inviteTask = (overrides: Partial<EntryMethodData> = {}): EntryMethodData => ({
  entryMethodId: 51,
  title: 'Convide amigos',
  description: null,
  points: 2,
  entryType: T.EMAIL_INVITE,
  icon: null,
  url: null,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  sortOrder: 0,
  referralLimit: null,
  ...overrides,
});

const sentRows = (count: number): EntryCompletionInput[] =>
  Array.from({ length: count }, () => ({ entryMethodId: 51, completedAt: '2026-12-06T12:00:00', status: 1 }));

const renderCard = (props: Partial<EntryMethodCardProps> = {}) =>
  render(<EntryMethodCard entry={inviteTask()} state="available" joined mode="live" {...props} />);

const fields = () => screen.getAllByRole('textbox');

describe('local checks', () => {
  it('flags format, own e-mail and repeated e-mails; empty fields are ignored', () => {
    expect(validateInviteEmails(['bia@example.com', '', 'nope', 'ANA@example.com', 'Bia@Example.com'], 'ana@example.com'))
      .toEqual([null, null, 'INVALID_EMAIL', 'SELF', 'DUPLICATE']);
  });
});

describe('"Convidar amigos por e-mail" card', () => {
  it('starts with one field, adds up to 5 (focus on the new one) and removes with the focus on the next', async () => {
    const user = userEvent.setup();
    renderCard();

    expect(screen.getByText(`${P}.intro(count=2,limit=20)`)).toBeInTheDocument();
    expect(screen.getByText(`${P}.count(count=0,limit=20)`)).toBeInTheDocument();
    expect(fields()).toHaveLength(1);
    expect(screen.queryByRole('button', { name: /remove/ })).not.toBeInTheDocument();

    const add = screen.getByRole('button', { name: `${P}.add` });
    for (let i = 2; i <= 5; i += 1) {
      await user.click(add);
      expect(screen.getByLabelText(`${P}.fieldLabel(n=${i})`)).toHaveFocus();
    }
    expect(fields()).toHaveLength(5);
    expect(screen.queryByRole('button', { name: `${P}.add` })).not.toBeInTheDocument();
    expect(screen.getByText(`${P}.announceAdded(n=5)`)).toHaveAttribute('aria-live', 'polite');

    await user.type(screen.getByLabelText(`${P}.fieldLabel(n=3)`), 'c@example.com');
    await user.click(screen.getByRole('button', { name: `${P}.remove(n=2)` }));
    expect(fields()).toHaveLength(4);
    // The field that was third is now the second one, and it has the focus.
    expect(screen.getByLabelText(`${P}.fieldLabel(n=2)`)).toHaveValue('c@example.com');
    expect(screen.getByLabelText(`${P}.fieldLabel(n=2)`)).toHaveFocus();
  });

  it('never offers more fields than the invites left', () => {
    renderCard({ entry: inviteTask({ referralLimit: 5 }), completions: sentRows(3) });
    expect(screen.getByText(`${P}.count(count=3,limit=5)`)).toBeInTheDocument();
    expect(screen.getByText(`${P}.hint(count=2,max=2)`)).toBeInTheDocument();
  });

  it('checks locally before sending: errors on the fields, focus on the first one', async () => {
    const user = userEvent.setup();
    const onInviteFriends = vi.fn();
    renderCard({ onInviteFriends, participantEmail: 'ana@example.com' });

    await user.click(screen.getByRole('button', { name: /^entryMethod\.emailInvite\.submit/ }));
    expect(document.getElementById('em-51-msg')).toHaveTextContent(`${P}.empty`);
    expect(fields()[0]).toHaveFocus();

    await user.type(fields()[0], 'ana@example.com');
    await user.click(screen.getByRole('button', { name: `${P}.add` }));
    await user.type(fields()[1], 'nope');
    await user.click(screen.getByRole('button', { name: /^entryMethod\.emailInvite\.submit/ }));

    expect(onInviteFriends).not.toHaveBeenCalled();
    expect(fields()[0]).toHaveAttribute('aria-invalid', 'true');
    expect(fields()[0]).toHaveAccessibleDescription(expect.stringContaining(`${P}.fieldError.SELF`));
    expect(fields()[1]).toHaveAccessibleDescription(expect.stringContaining(`${P}.fieldError.INVALID_EMAIL`));
    expect(fields()[0]).toHaveFocus();
  });

  it('mixed result: one line per e-mail, INVALID_EMAIL and SEND_FAILED back to the fields, focus on the result', async () => {
    const user = userEvent.setup();
    const outcome: EmailInviteOutcome = {
      ok: true,
      entriesEarned: 2,
      results: [
        { email: 'bia@example.com', status: 'sent' },
        { email: 'caio@exemplo', status: 'INVALID_EMAIL' },
        { email: 'duda@example.com', status: 'SEND_FAILED' },
        { email: 'eva@example.com', status: 'ALREADY_INVITED' },
      ],
    };
    const onInviteFriends = vi.fn().mockResolvedValue(outcome);
    renderCard({ onInviteFriends });

    const emails = ['bia@example.com', 'caio@exemplo.com', 'duda@example.com', 'eva@example.com'];
    for (let i = 0; i < emails.length; i += 1) {
      if (i > 0) await user.click(screen.getByRole('button', { name: `${P}.add` }));
      await user.type(fields()[i], emails[i]);
    }
    await user.click(screen.getByRole('button', { name: /^entryMethod\.emailInvite\.submit/ }));

    expect(onInviteFriends).toHaveBeenCalledWith(51, emails);
    const title = await screen.findByRole('heading', { name: `${P}.resultTitle` });
    await waitFor(() => expect(title).toHaveFocus());
    const result = title.closest('section') as HTMLElement;
    const lines = within(result).getAllByRole('listitem');
    expect(lines).toHaveLength(4);
    expect(lines[0]).toHaveTextContent(`bia@example.com ${P}.status.sent(count=2)`);
    expect(lines[3]).toHaveTextContent(`${P}.status.ALREADY_INVITED`);
    // Summary announced politely.
    expect(screen.getByText(`${P}.summarySent(count=1,points=2) ${P}.summaryFailed(count=3)`, { selector: '[aria-live]' }))
      .toBeInTheDocument();

    expect(fields()).toHaveLength(2);
    expect(fields()[0]).toHaveValue('caio@exemplo');
    expect(fields()[0]).toHaveAccessibleDescription(expect.stringContaining(`${P}.fieldError.INVALID_EMAIL`));
    expect(fields()[1]).toHaveValue('duda@example.com');
    expect(fields()[1]).toHaveAccessibleDescription(expect.stringContaining(`${P}.fieldError.SEND_FAILED`));
  });

  it('NO_INVITE_SENT: the result shows and the summary is assertive', async () => {
    const user = userEvent.setup();
    const onInviteFriends = vi.fn().mockResolvedValue({
      ok: false, code: 'NO_INVITE_SENT', entriesEarned: 0, results: [{ email: 'eva@example.com', status: 'ALREADY_REGISTERED' }],
    } satisfies EmailInviteOutcome);
    renderCard({ onInviteFriends });

    await user.type(fields()[0], 'eva@example.com');
    await user.click(screen.getByRole('button', { name: /^entryMethod\.emailInvite\.submit/ }));

    expect(await screen.findByRole('heading', { name: `${P}.resultTitle` })).toBeInTheDocument();
    expect(document.getElementById('em-51-msg')).toHaveTextContent('entryMethod.errors.NO_INVITE_SENT');
    expect(document.getElementById('em-51-msg')).toHaveAttribute('aria-live', 'assertive');
  });

  it('limit reached: no form, "Limite atingido" and the list of masked invites', () => {
    renderCard({
      entry: inviteTask({ referralLimit: 2 }),
      state: 'inviteCapped',
      completions: sentRows(2),
      invites: [
        { maskedEmail: 'bi***@example.com', createdAt: '2026-12-06T12:00:00', registered: true },
        { maskedEmail: 'du***@example.com', createdAt: '2026-12-05T12:00:00', registered: false },
      ],
    });

    expect(screen.queryByRole('form')).not.toBeInTheDocument();
    expect(screen.queryAllByRole('textbox')).toHaveLength(0);
    expect(screen.getAllByText(`${P}.capped`).length).toBeGreaterThan(0);
    expect(screen.getByText(`${P}.cappedText(count=4)`)).toBeInTheDocument();
    const list = screen.getByRole('heading', { name: `${P}.sentListTitle(count=2)` }).closest('section') as HTMLElement;
    expect(within(list).getByText('bi***@example.com')).toBeInTheDocument();
    expect(within(list).getByText(`${P}.registered`)).toBeInTheDocument();
    expect(within(list).getByText(/entryMethod\.emailInvite\.invitedOn\(date=/)).toBeInTheDocument();
  });
});

describe('builder: e-mail actions', () => {
  const item = (overrides: Partial<EntryMethodFormItem>): EntryMethodFormItem => ({
    key: 'k1', entryType: T.EMAIL_INVITE, title: 'Convide', entries: 2, daily: false, mandatory: false,
    unlockAfterPoints: 0, targetUrl: '', referralLimit: null, ...overrides,
  });

  const renderFields = (entry: EntryMethodFormItem, emailRequired?: boolean, error?: string) => {
    const update = vi.fn();
    render(
      <EntryKindFields
        item={entry}
        campaign={{ title: 'Summer', endTime: '', timezone: '', emailRequired }}
        fieldId={(field) => `f-${field}`}
        errorText={(field) => (field === 'referralLimit' ? error : undefined)}
        update={update}
        markTouched={vi.fn()}
      />,
    );
    return update;
  };

  it('51: "Convites que pontuam" from 1 to 20, empty = null', async () => {
    const user = userEvent.setup();
    const update = renderFields(item({}), true, 'campaignBuilder.entries.errors.inviteLimitRange');
    const input = screen.getByLabelText(/campaignBuilder\.entries\.fields\.inviteLimit/);
    expect(input).toHaveAttribute('min', '1');
    expect(input).toHaveAttribute('max', '20');
    expect(input).toHaveAccessibleDescription(expect.stringContaining('campaignBuilder.entries.errors.inviteLimitRange'));
    await user.type(input, '7');
    expect(update).toHaveBeenLastCalledWith({ referralLimit: 7 });
  });

  it('50: explanation, plus the warning only when the e-mail is optional', () => {
    renderFields(item({ entryType: T.CONFIRM_EMAIL }), true);
    expect(screen.getByText('campaignBuilder.entries.fields.confirmEmailNote')).toBeInTheDocument();
    expect(screen.queryByText('campaignBuilder.entries.fields.confirmEmailNeedsEmail')).not.toBeInTheDocument();
  });

  it('50 with "E-mail obrigatório" off warns that participants without e-mail cannot do it', () => {
    renderFields(item({ entryType: T.CONFIRM_EMAIL }), false);
    expect(screen.getByText('campaignBuilder.entries.fields.confirmEmailNeedsEmail')).toBeInTheDocument();
  });

  it('Login step: "Exigir confirmação de e-mail" turns on and locks "E-mail obrigatório", with the reason', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    const values = { nameRequired: true, emailRequired: false, phoneRequired: false, requireEmailVerification: false };
    const { rerender } = render(<LoginStep values={values} onChange={onChange} />);

    await user.click(screen.getByRole('checkbox', { name: /campaignBuilder\.settings\.requireEmailVerification/ }));
    expect(onChange).toHaveBeenCalledWith('requireEmailVerification', true);
    expect(onChange).toHaveBeenCalledWith('emailRequired', true);

    rerender(<LoginStep values={{ ...values, requireEmailVerification: true }} onChange={onChange} />);
    const email = screen.getByRole('checkbox', { name: /campaignBuilder\.login\.emailRequired/ });
    expect(email).toBeChecked();
    expect(email).toBeDisabled();
    expect(email).toHaveAccessibleDescription(expect.stringContaining('campaignBuilder.login.emailLockedByVerification'));
  });
});
