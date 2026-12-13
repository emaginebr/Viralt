import { useEffect, useRef, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCalendar } from '@fortawesome/free-solid-svg-icons';
import { Alert, Button, Input, Modal, ModalClose, Radio, RadioGroup } from '../../Components/ui';
import { ApiError } from '../../Services/apiHelpers';
import { useAccessToken } from '../../hooks/useAccessToken';
import { ACCESS_TOKEN_NAME_MAX } from '../../types/accessToken';
import {
  DEFAULT_EXPIRY,
  EXPIRY_OPTIONS,
  MAX_EXPIRY_DAYS,
  addDays,
  endOfDayIso,
  formatDate,
  resolveExpiryDay,
  startOfDay,
  toDateInputValue,
  toLocale,
  type ExpiryOption,
} from './accessTokenFormat';
import { CopyButton, LiveRegion, selectContents, useLiveAnnouncer } from './CopyButton';
import { McpClientTabs } from './McpHowTo';

const FORM_ID = 'create-token-form';

type FormAlert = 'TOO_MANY_TOKENS' | 'INTERACTIVE_SESSION_REQUIRED' | 'PLAN_LIMIT_REACHED' | 'generic';

interface FieldErrors {
  name?: string;
  date?: string;
}

/** Step 2 data. `value` lives only here and is dropped when the modal closes. */
interface CreatedToken {
  name: string;
  expiresAt: string;
  value: string;
}

export interface CreateTokenModalProps {
  open: boolean;
  /** Called when the modal closes (Cancelar, X, Esc in step 1, Concluir in step 2). */
  onClose: (created: boolean) => void;
  /** Resolved MCP address (with the `{origin}/mcp` fallback already applied). */
  mcpUrl: string;
  /** The API refused with TOO_MANY_TOKENS: the page reloads the list behind the modal. */
  onLimitReached: () => void;
  /** Feature 017: the API refused with PLAN_LIMIT_REACHED (`limit: mcp`). */
  onPlanLimit?: () => void;
  /** Lets the page move the focus elsewhere when the opener became disabled. */
  onCloseAutoFocus?: (event: Event) => void;
}

/** "Criar token" modal (design §6): step 1 form, step 2 "Copie seu token" with the filled blocks. */
const CreateTokenModal = ({ open, onClose, mcpUrl, onLimitReached, onPlanLimit, onCloseAutoFocus }: CreateTokenModalProps) => {
  const { t, i18n } = useTranslation();
  const locale = toLocale(i18n.resolvedLanguage || i18n.language);
  const { insertToken } = useAccessToken();
  const { message, announce } = useLiveAnnouncer();

  const today = startOfDay(new Date());
  const minDate = toDateInputValue(addDays(today, 1));
  const maxDay = addDays(today, MAX_EXPIRY_DAYS);
  const maxDate = toDateInputValue(maxDay);

  const [name, setName] = useState<string>('');
  const [expiry, setExpiry] = useState<ExpiryOption>(DEFAULT_EXPIRY);
  const [customDate, setCustomDate] = useState<string>(() => toDateInputValue(addDays(startOfDay(new Date()), 90)));
  const [errors, setErrors] = useState<FieldErrors>({});
  const [formAlert, setFormAlert] = useState<FormAlert | null>(null);
  const [submitting, setSubmitting] = useState<boolean>(false);
  const [created, setCreated] = useState<CreatedToken | null>(null);

  const nameRef = useRef<HTMLInputElement>(null);
  const dateRef = useRef<HTMLInputElement>(null);
  const tokenRef = useRef<HTMLInputElement>(null);

  const expiryDay = resolveExpiryDay(expiry, customDate);
  const step: 'form' | 'created' = created ? 'created' : 'form';

  /** Drops everything, including the token value (design §6.2 "Ao fechar"). */
  const reset = (): void => {
    setName('');
    setExpiry(DEFAULT_EXPIRY);
    setCustomDate(toDateInputValue(addDays(startOfDay(new Date()), 90)));
    setErrors({});
    setFormAlert(null);
    setSubmitting(false);
    setCreated(null);
  };

  const close = (): void => {
    const wasCreated = created !== null;
    reset();
    onClose(wasCreated);
  };

  // Step 2: the token field receives the focus with its value selected.
  useEffect(() => {
    if (step !== 'created') return;
    const field = tokenRef.current;
    if (field) {
      field.focus();
      field.select();
    }
  }, [step]);

  // Form alerts receive the focus (design §6.1).
  useEffect(() => {
    if (!formAlert) return;
    document.getElementById('create-token-alert')?.focus();
  }, [formAlert]);

  const failField = (field: keyof FieldErrors, text: string): void => {
    const next: FieldErrors = {};
    next[field] = text;
    setErrors(next);
    if (field === 'name') nameRef.current?.focus();
    else dateRef.current?.focus();
  };

  const handleSubmit = async (event: FormEvent<HTMLFormElement>): Promise<void> => {
    event.preventDefault();
    if (submitting) return;
    setFormAlert(null);
    const trimmed = name.trim();
    if (!trimmed) {
      failField('name', t('access_tokens.errors.NAME_REQUIRED'));
      return;
    }
    if (trimmed.length > ACCESS_TOKEN_NAME_MAX) {
      failField('name', t('access_tokens.errors.NAME_TOO_LONG'));
      return;
    }
    if (!expiryDay) {
      failField('date', t('access_tokens.errors.EXPIRES_AT_INVALID'));
      return;
    }
    setErrors({});
    setSubmitting(true);
    try {
      const result = await insertToken({ name: trimmed, expiresAt: endOfDayIso(expiryDay) });
      setSubmitting(false);
      if (result.sucesso && result.token && result.value) {
        setCreated({ name: result.token.name, expiresAt: result.token.expiresAt, value: result.value });
        return;
      }
      setFormAlert('generic');
    } catch (err) {
      setSubmitting(false);
      const code = err instanceof ApiError ? err.code : null;
      switch (code) {
        case 'NAME_REQUIRED':
        case 'NAME_TOO_LONG':
          failField('name', t(`access_tokens.errors.${code}`));
          return;
        case 'EXPIRES_AT_INVALID':
          if (expiry === 'custom') failField('date', t('access_tokens.errors.EXPIRES_AT_INVALID'));
          else setErrors({ date: t('access_tokens.errors.EXPIRES_AT_INVALID') });
          return;
        case 'TOO_MANY_TOKENS':
          setFormAlert('TOO_MANY_TOKENS');
          onLimitReached();
          return;
        case 'INTERACTIVE_SESSION_REQUIRED':
          setFormAlert('INTERACTIVE_SESSION_REQUIRED');
          return;
        case 'PLAN_LIMIT_REACHED':
          // Feature 017: the plan has no MCP (limit: mcp); the page shows the plan notice.
          setFormAlert('PLAN_LIMIT_REACHED');
          onPlanLimit?.();
          return;
        default:
          setFormAlert('generic');
      }
    }
  };

  const alertText = formAlert === 'generic'
    ? t('access_tokens.errors.generic')
    : formAlert ? t(`access_tokens.errors.${formAlert}`) : '';

  const expiryError = expiry === 'custom' ? undefined : errors.date;

  const formStep = (
    <form id={FORM_ID} noValidate onSubmit={(event) => { void handleSubmit(event); }} className="flex flex-col gap-5">
      {formAlert && (
        <Alert
          id="create-token-alert"
          tabIndex={-1}
          variant="danger"
          dismissible={formAlert === 'generic'}
          dismissLabel={t('shared.dismissAlert')}
          onDismiss={() => { setFormAlert(null); }}
        >
          {alertText}
        </Alert>
      )}
      <Input
        ref={nameRef}
        id="create-token-name"
        label={t('access_tokens.create_modal.name_label')}
        placeholder={t('access_tokens.create_modal.name_placeholder')}
        required
        maxLength={ACCESS_TOKEN_NAME_MAX}
        autoComplete="off"
        value={name}
        error={errors.name}
        hint={<span className="tabular-nums">{t('access_tokens.create_modal.name_hint', { count: name.length })}</span>}
        onChange={(event) => { setName(event.target.value); }}
      />
      <RadioGroup legend={t('access_tokens.create_modal.expiry_legend')} error={expiryError}>
        <div className="flex flex-wrap gap-2">
          {EXPIRY_OPTIONS.map((option) => (
            <Radio
              key={option}
              name="create-token-expiry"
              value={option}
              checked={expiry === option}
              onChange={() => {
                setExpiry(option);
                setErrors((prev) => ({ ...prev, date: undefined }));
              }}
              label={t(`access_tokens.create_modal.expiry_${option}`)}
              wrapperClassName="min-h-11 rounded-full border border-input px-4 has-[:checked]:border-primary has-[:checked]:bg-primary-subtle"
            />
          ))}
        </div>
      </RadioGroup>
      {expiry === 'custom' && (
        <Input
          ref={dateRef}
          id="create-token-date"
          type="date"
          label={t('access_tokens.create_modal.date_label')}
          required
          min={minDate}
          max={maxDate}
          value={customDate}
          error={errors.date}
          hint={t('access_tokens.create_modal.date_hint', { max: formatDate(maxDay, locale) })}
          onChange={(event) => { setCustomDate(event.target.value); }}
        />
      )}
      <p aria-live="polite" className="flex items-center gap-2 text-sm text-muted-foreground">
        <FontAwesomeIcon icon={faCalendar} aria-hidden="true" />
        <span>
          {expiryDay ? t('access_tokens.create_modal.expires_preview', { date: formatDate(expiryDay, locale) }) : ''}
        </span>
      </p>
    </form>
  );

  const createdStep = created && (
    <div className="flex flex-col gap-5">
      <Alert variant="warning" title={t('access_tokens.created.warning_title')}>
        {t('access_tokens.created.warning_body')}
      </Alert>
      <Input
        ref={tokenRef}
        id="created-token-value"
        label={t('access_tokens.created.token_label')}
        readOnly
        value={created.value}
        spellCheck={false}
        autoComplete="off"
        className="font-mono text-sm"
        onFocus={(event) => { event.currentTarget.select(); }}
        rightAddon={
          <CopyButton
            variant="primary"
            text={created.value}
            ariaLabel={t('access_tokens.copy.token_aria')}
            copiedMessage={t('access_tokens.copy.token_copied')}
            announce={announce}
            onSelectFallback={() => { selectContents(tokenRef.current); }}
          />
        }
      />
      <div className="flex flex-col gap-3">
        <h3 className="font-display text-lg font-semibold">{t('access_tokens.created.how_to_title')}</h3>
        <McpClientTabs mcpUrl={mcpUrl} token={created.value} announce={announce} />
      </div>
    </div>
  );

  const footer = step === 'form' ? (
    <>
      <ModalClose asChild>
        <Button variant="outline" disabled={submitting}>{t('access_tokens.create_modal.cancel')}</Button>
      </ModalClose>
      <Button
        type="submit"
        form={FORM_ID}
        variant="primary"
        loading={submitting}
        loadingText={t('access_tokens.create_modal.submitting')}
        disabled={formAlert === 'TOO_MANY_TOKENS'}
      >
        {t('access_tokens.create_modal.submit')}
      </Button>
    </>
  ) : (
    <Button variant="primary" onClick={close}>{t('access_tokens.created.done')}</Button>
  );

  return (
    <Modal
      open={open}
      onOpenChange={(next) => { if (!next) close(); }}
      size="lg"
      title={step === 'form' ? t('access_tokens.create_modal.title') : t('access_tokens.created.title')}
      description={
        step === 'form' || !created
          ? t('access_tokens.create_modal.description')
          : t('access_tokens.created.description', { name: created.name, date: formatDate(created.expiresAt, locale) })
      }
      initialFocus={nameRef}
      // Step 2: Esc, overlay and X do not close; only "Concluir" (deliberate). Also while sending.
      preventClose={step === 'created' || submitting}
      closeLabel={t('shared.close')}
      onCloseAutoFocus={onCloseAutoFocus}
      footer={footer}
    >
      <LiveRegion message={message} />
      {step === 'form' ? formStep : createdStep}
    </Modal>
  );
};

export default CreateTokenModal;
