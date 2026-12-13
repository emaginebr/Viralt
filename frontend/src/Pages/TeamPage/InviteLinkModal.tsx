import { useEffect, useRef, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Alert, Button, Checkbox, Input, Modal, ModalClose, Select } from '../../Components/ui';
import { ApiError, isPlanLimitError } from '../../Services/apiHelpers';
import { useTeam } from '../../hooks/useTeam';
import { TEAM_LINK_DEFAULT_DAYS, TEAM_LINK_MAX_USES, TEAM_LINK_MIN_USES } from '../../types/team';
import { CopyButton, LiveRegion, selectContents, useLiveAnnouncer } from '../AccessTokenPage/CopyButton';
import { LINK_DAY_OPTIONS, formatShortDateTime, toLocale } from './teamFormat';

const FORM_ID = 'team-invite-link-form';

/** Step 2 data: `url` lives only here and is dropped when the modal closes. */
interface CreatedLink {
  url: string;
  expiresAt: string;
  maxUses: number | null;
}

export interface InviteLinkModalProps {
  open: boolean;
  /** `created`: a link was generated (the page reloads the invites). */
  onClose: (created: boolean) => void;
  /** Feature 017: 403 PLAN_LIMIT_REACHED (the plan of the account has no team). */
  onPlanLimit: (error: ApiError) => void;
}

/** "Gerar link de convite" in two steps (docs/design/teams.md §2.4): data, then the URL shown once. */
const InviteLinkModal = ({ open, onClose, onPlanLimit }: InviteLinkModalProps) => {
  const { t, i18n } = useTranslation();
  const locale = toLocale(i18n.resolvedLanguage || i18n.language);
  const { inviteLink } = useTeam();
  const { message, announce } = useLiveAnnouncer();

  const [days, setDays] = useState<number>(TEAM_LINK_DEFAULT_DAYS);
  const [limitUses, setLimitUses] = useState(false);
  const [maxUses, setMaxUses] = useState('1');
  const [usesError, setUsesError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [created, setCreated] = useState<CreatedLink | null>(null);

  const daysRef = useRef<HTMLSelectElement>(null);
  const usesRef = useRef<HTMLInputElement>(null);
  const urlRef = useRef<HTMLInputElement>(null);

  const step: 'form' | 'created' = created ? 'created' : 'form';
  const expiresPreview = formatShortDateTime(new Date(Date.now() + days * 86400000), locale);

  useEffect(() => {
    if (step !== 'created') return;
    urlRef.current?.focus();
    urlRef.current?.select();
  }, [step]);

  const reset = (): void => {
    setDays(TEAM_LINK_DEFAULT_DAYS);
    setLimitUses(false);
    setMaxUses('1');
    setUsesError(null);
    setFormError(null);
    setSubmitting(false);
    setCreated(null);
  };

  const close = (): void => {
    const wasCreated = created !== null;
    reset();
    onClose(wasCreated);
  };

  const handleSubmit = async (event: FormEvent<HTMLFormElement>): Promise<void> => {
    event.preventDefault();
    if (submitting) return;
    setFormError(null);
    let uses: number | null = null;
    if (limitUses) {
      const value = Number(maxUses);
      if (!Number.isInteger(value) || value < TEAM_LINK_MIN_USES || value > TEAM_LINK_MAX_USES) {
        setUsesError(t('team.inviteLink.maxUsesInvalid'));
        usesRef.current?.focus();
        return;
      }
      uses = value;
    }
    setUsesError(null);
    setSubmitting(true);
    try {
      const result = await inviteLink({ expiresInDays: days, maxUses: uses });
      setSubmitting(false);
      if (!result.sucesso || !result.invite || !result.url) {
        setFormError(t('team.errors.generic'));
        return;
      }
      setCreated({ url: result.url, expiresAt: result.invite.expiresAt, maxUses: result.invite.maxUses });
    } catch (err) {
      setSubmitting(false);
      if (isPlanLimitError(err)) {
        // Feature 017: the plan has no team (limit: team) → toast with "Ver planos" (by the page).
        reset();
        onPlanLimit(err);
        return;
      }
      setFormError(t('team.errors.generic'));
    }
  };

  const dayLabel = (value: number): string =>
    (value === 1 ? t('team.inviteLink.day') : t('team.inviteLink.days', { count: value }));

  const formStep = (
    <form id={FORM_ID} noValidate onSubmit={(event) => { void handleSubmit(event); }} className="flex flex-col gap-4">
      {formError && <Alert variant="danger">{formError}</Alert>}
      <Select
        ref={daysRef}
        id="team-link-days"
        label={t('team.inviteLink.expires')}
        hint={t('team.inviteLink.expiresAt', { date: expiresPreview })}
        value={days}
        onChange={(event) => { setDays(Number(event.target.value)); }}
        options={LINK_DAY_OPTIONS.map((value) => ({ value, label: dayLabel(value) }))}
      />
      <Checkbox
        id="team-link-limit"
        label={t('team.inviteLink.limitUses')}
        description={limitUses ? undefined : t('team.inviteLink.unlimited')}
        checked={limitUses}
        onChange={(event) => { setLimitUses(event.target.checked); setUsesError(null); }}
      />
      {limitUses && (
        <Input
          ref={usesRef}
          id="team-link-max-uses"
          type="number"
          inputMode="numeric"
          min={TEAM_LINK_MIN_USES}
          max={TEAM_LINK_MAX_USES}
          label={t('team.inviteLink.maxUses')}
          hint={t('team.inviteLink.maxUsesHint')}
          value={maxUses}
          error={usesError ?? undefined}
          onChange={(event) => { setMaxUses(event.target.value); }}
        />
      )}
    </form>
  );

  const createdStep = created && (
    <div className="flex flex-col gap-4">
      <Alert variant="warning" title={t('team.inviteLink.onceTitle')}>{t('team.inviteLink.onceText')}</Alert>
      <Input
        ref={urlRef}
        id="team-link-url"
        label={t('team.inviteLink.field')}
        readOnly
        value={created.url}
        spellCheck={false}
        autoComplete="off"
        className="font-mono text-sm"
        onFocus={(event) => { event.currentTarget.select(); }}
        rightAddon={
          <CopyButton
            variant="primary"
            text={created.url}
            ariaLabel={t('team.inviteLink.copyLabel')}
            copiedMessage={t('team.inviteLink.copied')}
            announce={announce}
            onSelectFallback={() => { selectContents(urlRef.current); }}
          />
        }
      />
    </div>
  );

  const resultDescription = created
    ? created.maxUses === null
      ? t('team.inviteLink.resultDescription', { date: formatShortDateTime(created.expiresAt, locale) })
      : t('team.inviteLink.resultDescriptionUses', {
        date: formatShortDateTime(created.expiresAt, locale), count: created.maxUses,
      })
    : '';

  const footer = step === 'form' ? (
    <>
      <ModalClose asChild>
        <Button variant="outline" disabled={submitting}>{t('team.members.cancel')}</Button>
      </ModalClose>
      <Button type="submit" form={FORM_ID} variant="primary" loading={submitting} loadingText={t('team.inviteLink.generating')}>
        {t('team.inviteLink.submit')}
      </Button>
    </>
  ) : (
    <Button variant="primary" onClick={close}>{t('team.inviteLink.done')}</Button>
  );

  return (
    <Modal
      open={open}
      onOpenChange={(next) => { if (!next) close(); }}
      size="sm"
      title={step === 'form' ? t('team.inviteLink.title') : t('team.inviteLink.resultTitle')}
      description={step === 'form' ? t('team.inviteLink.description') : resultDescription}
      initialFocus={daysRef}
      // Step 2: only "Concluir" closes (the URL is never shown again), as in access-tokens.md §6.2.
      preventClose={step === 'created' || submitting}
      closeLabel={t('shared.close')}
      footer={footer}
    >
      <LiveRegion message={message} />
      {step === 'form' ? formStep : createdStep}
    </Modal>
  );
};

export default InviteLinkModal;
