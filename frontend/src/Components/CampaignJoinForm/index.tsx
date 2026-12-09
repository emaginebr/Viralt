import { useCallback, useRef, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faLock, faTicket } from '@fortawesome/free-solid-svg-icons';
import { publicService, toParticipantLanguage, type RegisterData } from '../../Services/publicService';
import type { CampaignInfo } from '../../types/campaign';
import { Alert, Button, Checkbox, Input } from '../ui';

interface CampaignJoinFormProps {
  campaign: CampaignInfo;
  /** Public referral code of the `?ref=` link (never the secret token). */
  refToken: string | null;
  /**
   * Called after a successful registration with the secret participant token (kept only in
   * localStorage) and the public referral code (`referralLink` of the response), used in `?ref=`.
   */
  onRegistered: (token: string, referralCode: string | null, email: string | null) => void;
  /** Prefix for the field ids (two forms never share the same document, but ids stay explicit). */
  idPrefix: string;
  /** Widget layout: tighter spacing, no hints and no privacy note. */
  compact?: boolean;
  /** Labels the <form> (id of the visible heading). */
  labelledBy?: string;
}

type JoinField = 'name' | 'email' | 'phone' | 'terms';
type JoinErrors = Partial<Record<JoinField, string>>;

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const FIELD_ORDER: JoinField[] = ['name', 'email', 'phone', 'terms'];

/**
 * Participant registration form (docs/design/components.md §18.4), shared by the public page and
 * the widget. Validates on submit and, after the first submit, on blur; field errors are linked by
 * aria-describedby (ui/Input) and the server error is an Alert `danger` above the fields.
 */
const CampaignJoinForm = ({ campaign, refToken, onRegistered, idPrefix, compact = false, labelledBy }: CampaignJoinFormProps) => {
  const { t, i18n } = useTranslation();
  /** Active language (feature 010): the participant's e-mails go in it. */
  const language = toParticipantLanguage(i18n?.resolvedLanguage || i18n?.language);

  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('');
  const [acceptedTerms, setAcceptedTerms] = useState(false);
  const [errors, setErrors] = useState<JoinErrors>({});
  const [submitted, setSubmitted] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);

  const refs = {
    name: useRef<HTMLInputElement>(null),
    email: useRef<HTMLInputElement>(null),
    phone: useRef<HTMLInputElement>(null),
    terms: useRef<HTMLInputElement>(null),
  };

  const validate = useCallback((): JoinErrors => {
    const next: JoinErrors = {};
    if (campaign.nameRequired && !name.trim()) next.name = t('public.errors.name_required');
    if (campaign.emailRequired && !email.trim()) next.email = t('public.errors.email_required');
    else if (email.trim() && !EMAIL_PATTERN.test(email.trim())) next.email = t('public.errors.email_invalid');
    if (campaign.phoneRequired && !phone.trim()) next.phone = t('public.errors.phone_required');
    if (campaign.termsUrl && !acceptedTerms) next.terms = t('public.errors.terms_required');
    return next;
  }, [campaign, name, email, phone, acceptedTerms, t]);

  const revalidate = useCallback(
    (field: JoinField): void => {
      if (!submitted) return;
      const next = validate();
      setErrors((prev): JoinErrors => {
        const updated: JoinErrors = { ...prev };
        updated[field] = next[field];
        return updated;
      });
    },
    [submitted, validate],
  );

  const handleSubmit = useCallback(
    async (e: FormEvent<HTMLFormElement>): Promise<void> => {
      e.preventDefault();
      setSubmitted(true);
      setServerError(null);

      const next = validate();
      setErrors(next);
      const firstInvalid = FIELD_ORDER.find((field) => next[field]);
      if (firstInvalid) {
        refs[firstInvalid].current?.focus();
        return;
      }

      try {
        setSubmitting(true);
        const data: RegisterData = {
          campaignSlug: campaign.slug ?? '',
          name: name.trim(),
          email: email.trim(),
          phone: phone.trim(),
          birthday: null,
          referralToken: refToken,
          language,
        };
        const result = await publicService.register(data);
        if (result.sucesso && result.token) {
          // The e-mail stays in memory only (confirmation card, notice); never in storage.
          onRegistered(result.token, result.referralLink || null, email.trim() || null);
        } else {
          setServerError(result.mensagem || t('public.errors.register_failed'));
        }
      } catch (err) {
        setServerError(err instanceof Error ? err.message : t('public.errors.register_failed'));
      } finally {
        setSubmitting(false);
      }
    },
    // `refs` only holds useRef objects, which are stable between renders.
    [validate, campaign.slug, name, email, phone, refToken, language, onRegistered, t],
  );

  const optional = <span className="font-normal text-muted-foreground">{t('shared.optional')}</span>;

  return (
    <form
      noValidate
      onSubmit={handleSubmit}
      aria-labelledby={labelledBy}
      className="flex flex-col gap-4"
    >
      {serverError && (
        <Alert
          variant="danger"
          title={t('public.errors.register_title')}
          dismissible
          dismissLabel={t('shared.dismissAlert')}
          onDismiss={() => setServerError(null)}
        >
          {serverError}
        </Alert>
      )}

      {/* Side by side when the `@container/join` card (public page) is wide enough (§6.3). */}
      <div className="grid gap-4 @lg/join:grid-cols-2">
        <Input
          ref={refs.name}
          id={`${idPrefix}-name`}
          name="name"
          autoComplete="name"
          label={campaign.nameRequired ? t('public.name_label') : <>{t('public.name_label')} {optional}</>}
          required={campaign.nameRequired}
          placeholder={t('public.name_placeholder')}
          value={name}
          error={errors.name}
          onChange={(e) => setName(e.target.value)}
          onBlur={() => revalidate('name')}
        />

        <Input
          ref={refs.email}
          id={`${idPrefix}-email`}
          name="email"
          type="email"
          autoComplete="email"
          inputMode="email"
          label={campaign.emailRequired ? t('public.email_label') : <>{t('public.email_label')} {optional}</>}
          required={campaign.emailRequired}
          placeholder={t('public.email_placeholder')}
          hint={compact ? undefined : t('public.email_hint')}
          value={email}
          error={errors.email}
          onChange={(e) => setEmail(e.target.value)}
          onBlur={() => revalidate('email')}
        />

        {campaign.phoneRequired && (
          <Input
            ref={refs.phone}
            id={`${idPrefix}-phone`}
            name="phone"
            type="tel"
            autoComplete="tel"
            inputMode="tel"
            label={t('public.phone_label')}
            required
            placeholder={t('public.phone_placeholder')}
            value={phone}
            error={errors.phone}
            onChange={(e) => setPhone(e.target.value)}
            onBlur={() => revalidate('phone')}
          />
        )}
      </div>

      {campaign.termsUrl && (
        <Checkbox
          ref={refs.terms}
          id={`${idPrefix}-terms`}
          required
          checked={acceptedTerms}
          error={errors.terms}
          onChange={(e) => {
            setAcceptedTerms(e.target.checked);
            if (submitted && e.target.checked) setErrors((prev) => ({ ...prev, terms: undefined }));
          }}
          label={
            <span className="text-sm">
              {t('public.terms_prefix')}{' '}
              <a
                href={campaign.termsUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="rounded-sm font-semibold text-link underline underline-offset-2 hover:text-link-hover focus-ring"
              >
                {t('public.terms_link')}
                <span className="sr-only"> {t('shared.opensNewTab')}</span>
              </a>
            </span>
          }
        />
      )}

      {/* Footer: button + privacy note, in one row on a wide join card (§6.3). */}
      <div className="flex flex-col gap-2 @lg/join:flex-row @lg/join:items-center @lg/join:justify-between">
        <Button
          type="submit"
          variant="primary"
          size="lg"
          pop
          fullWidth
          loading={submitting}
          loadingText={t('public.joining')}
          leftIcon={<FontAwesomeIcon icon={faTicket} aria-hidden="true" />}
          className={compact ? undefined : '@lg/join:w-auto'}
        >
          {t('public.join_button')}
        </Button>

        {!compact && (
          <p className="flex items-center justify-center gap-1.5 text-center text-xs text-muted-foreground @lg/join:justify-start @lg/join:text-left">
            <FontAwesomeIcon icon={faLock} aria-hidden="true" />
            {t('public.privacy_note')}
          </p>
        )}
      </div>
    </form>
  );
};

export default CampaignJoinForm;
