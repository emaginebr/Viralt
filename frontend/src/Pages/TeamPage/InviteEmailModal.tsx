import { useRef, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { Alert, Button, Input, Modal, ModalClose } from '../../Components/ui';
import { ApiError, isPlanLimitError } from '../../Services/apiHelpers';
import { useTeam } from '../../hooks/useTeam';
import type { TeamInvite } from '../../types/team';
import { EMAIL_FORMAT } from './teamFormat';

const FORM_ID = 'team-invite-email-form';
const FIELD_CODES = new Set(['INVALID_EMAIL', 'CANNOT_INVITE_SELF', 'ALREADY_MEMBER']);

export interface InviteEmailModalProps {
  open: boolean;
  /** Lower-case e-mails with a pending invite (re-inviting replaces it). */
  pendingEmails: string[];
  onClose: () => void;
  /** Invite sent: the page focuses its row. */
  onSent: (invite: TeamInvite) => void;
  /** Feature 017: 403 PLAN_LIMIT_REACHED (the plan of the account has no team). */
  onPlanLimit: (error: ApiError) => void;
}

/** "Convidar por e-mail" (docs/design/teams.md §2.3). */
const InviteEmailModal = ({ open, pendingEmails, onClose, onSent, onPlanLimit }: InviteEmailModalProps) => {
  const { t } = useTranslation();
  const { inviteEmail } = useTeam();
  const [email, setEmail] = useState('');
  const [fieldError, setFieldError] = useState<string | null>(null);
  const [teamError, setTeamError] = useState<string | null>(null);
  const [sending, setSending] = useState(false);
  const emailRef = useRef<HTMLInputElement>(null);

  const reset = (): void => {
    setEmail('');
    setFieldError(null);
    setTeamError(null);
    setSending(false);
  };

  const close = (): void => {
    reset();
    onClose();
  };

  const failField = (text: string): void => {
    setFieldError(text);
    emailRef.current?.focus();
  };

  const handleSubmit = async (event: FormEvent<HTMLFormElement>): Promise<void> => {
    event.preventDefault();
    if (sending) return;
    setTeamError(null);
    const value = email.trim();
    if (!EMAIL_FORMAT.test(value)) {
      failField(t('team.errors.INVALID_EMAIL'));
      return;
    }
    setFieldError(null);
    setSending(true);
    const resent = pendingEmails.includes(value.toLowerCase());
    try {
      const result = await inviteEmail(value);
      if (!result.sucesso || !result.invite) {
        setSending(false);
        setTeamError(t('team.errors.generic'));
        return;
      }
      toast.success(t(resent ? 'team.inviteEmail.resent' : 'team.inviteEmail.sent', { email: value }));
      const invite = result.invite;
      reset();
      onClose();
      onSent(invite);
    } catch (err) {
      setSending(false);
      const code = err instanceof ApiError ? err.code : null;
      if (code && FIELD_CODES.has(code)) {
        failField(t(`team.errors.${code}`));
        return;
      }
      if (isPlanLimitError(err)) {
        // Feature 017: the plan has no team (limit: team) → toast with "Ver planos" (by the page).
        reset();
        onPlanLimit(err);
        return;
      }
      if (code === 'TEAM_INVITE_LIMIT' || (err instanceof ApiError && err.status === 429)) {
        setTeamError(t('team.errors.TEAM_INVITE_LIMIT'));
        return;
      }
      setTeamError(t('team.errors.generic'));
    }
  };

  return (
    <Modal
      open={open}
      onOpenChange={(next) => { if (!next) close(); }}
      size="sm"
      title={t('team.inviteEmail.title')}
      description={t('team.inviteEmail.description')}
      initialFocus={emailRef}
      preventClose={sending}
      closeLabel={t('shared.close')}
      footer={
        <>
          <ModalClose asChild>
            <Button variant="outline" disabled={sending}>{t('team.members.cancel')}</Button>
          </ModalClose>
          <Button type="submit" form={FORM_ID} variant="primary" loading={sending} loadingText={t('team.inviteEmail.sending')}>
            {t('team.inviteEmail.submit')}
          </Button>
        </>
      }
    >
      <form id={FORM_ID} noValidate onSubmit={(event) => { void handleSubmit(event); }} className="flex flex-col gap-4">
        {teamError && <Alert variant="danger">{teamError}</Alert>}
        <Input
          ref={emailRef}
          id="team-invite-email"
          type="email"
          inputMode="email"
          autoComplete="off"
          required
          label={t('team.inviteEmail.email')}
          value={email}
          error={fieldError ?? undefined}
          onChange={(event) => { setEmail(event.target.value); }}
        />
      </form>
    </Modal>
  );
};

export default InviteEmailModal;
