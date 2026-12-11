import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faArrowLeft, faCircleCheck, faClock, faPaperPlane, faRotateRight } from '@fortawesome/free-solid-svg-icons';
import { publicService } from '../../Services/publicService';
import { ApiError, loadParticipantToken } from '../../Services/apiHelpers';
import { campaignLogoSrc } from '../../Services/imageUrl';
import { RESEND_WAIT_SECONDS, useResendCountdown } from '../../hooks/useResendCountdown';
import ConfirmationResult, { confirmationOutcomeOf, type ConfirmationOutcome } from '../../Components/ConfirmationResult';
import { campaignThemeAttributes } from '../../Components/campaignTheme';
import { Button, Card, buttonClasses, cn } from '../../Components/ui';
import type { CampaignInfo } from '../../types/campaign';

interface ParticipantConfirmation {
  outcome: ConfirmationOutcome;
  earned: number;
  total: number | null;
  /** Slug of the answer (falls back to the URL one) */
  slug: string;
}

type RequestLine = { tone: 'success' | 'limit' | 'error'; text: string } | null;

/** Router state read by the campaign page: announces "E-mail confirmado. As tarefas foram liberadas." */
export interface CampaignReturnState {
  emailConfirmed?: boolean;
}

/**
 * `/c/:slug/confirm-email?code=` (components.md §35.1): confirms the participant's e-mail once
 * (guarded against the double effect of StrictMode), shows the points of the "Confirmar e-mail"
 * task and offers "Voltar para a campanha". Expired/used/invalid links offer "Pedir novo link":
 * sent right here when the participant token of the campaign is on this device, otherwise the
 * campaign page (where the participant signs in again and uses the card or the notice).
 */
const ConfirmParticipantEmailPage = () => {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { slug = '' } = useParams<{ slug: string }>();
  const [searchParams] = useSearchParams();
  const code = (searchParams.get('code') ?? '').trim();

  const [campaign, setCampaign] = useState<CampaignInfo | null>(null);
  const [result, setResult] = useState<ParticipantConfirmation>(() => ({
    outcome: code ? 'loading' : 'invalid', earned: 0, total: null, slug,
  }));
  const [requesting, setRequesting] = useState(false);
  const [requestLine, setRequestLine] = useState<RequestLine>(null);
  const [notice, setNotice] = useState('');
  const titleRef = useRef<HTMLHeadingElement>(null);
  /** Code already sent to the API: the effect runs twice under StrictMode, the call only once. */
  const confirmedCodeRef = useRef<string | null>(null);
  const mountedRef = useRef(true);

  useEffect(() => {
    mountedRef.current = true;
    return () => { mountedRef.current = false; };
  }, []);

  const announce = (text: string) => setNotice((prev) => (prev === text ? `${text} ` : text));

  const countdown = useResendCountdown({
    onWait: (seconds) => announce(t('entryMethod.confirmEmail.announceWait', { count: seconds })),
    onReady: () => announce(t('entryMethod.confirmEmail.ready')),
  });

  // Campaign header and theme (best effort: the result does not depend on it).
  useEffect(() => {
    if (!slug) return;
    publicService.getCampaign(slug)
      .then((data) => { if (mountedRef.current) setCampaign(data); })
      .catch(() => { /* header without the campaign */ });
  }, [slug]);

  const confirm = useCallback(async () => {
    setResult((prev) => ({ ...prev, outcome: 'loading' }));
    try {
      const answer = await publicService.confirmParticipantEmail(code);
      if (!mountedRef.current) return;
      const answerSlug = answer.campaignSlug || slug;
      if (answer.sucesso) {
        setResult({
          outcome: 'success',
          earned: answer.entriesEarned ?? 0,
          total: typeof answer.totalEntries === 'number' ? answer.totalEntries : null,
          slug: answerSlug,
        });
      } else {
        setResult({ outcome: confirmationOutcomeOf(answer.code), earned: 0, total: null, slug: answerSlug });
      }
    } catch {
      // Network, 5xx or the 429 of the policy `auth`: "Tentar de novo".
      if (mountedRef.current) setResult((prev) => ({ ...prev, outcome: 'error' }));
    }
  }, [code, slug]);

  useEffect(() => {
    if (!code || confirmedCodeRef.current === code) return;
    confirmedCodeRef.current = code;
    void confirm();
  }, [code, confirm]);

  const campaignTitle = campaign?.title ?? '';

  // The focus goes to the h1 (announced) when the loading ends; the tab title says the state.
  const stateTitle = (() => {
    switch (result.outcome) {
      case 'success': return t('confirmEmail.successTitle');
      case 'expired': return t('confirmEmail.expiredTitle');
      case 'used': return t('confirmEmail.usedTitle');
      case 'invalid': return t('confirmEmail.invalidTitle');
      case 'error': return t('confirmEmail.errorTitle');
      default: return '';
    }
  })();

  useEffect(() => {
    if (result.outcome === 'loading') return;
    titleRef.current?.focus();
  }, [result.outcome]);

  useEffect(() => {
    if (!stateTitle) return;
    document.title = campaignTitle ? `${stateTitle} | ${campaignTitle}` : stateTitle;
  }, [stateTitle, campaignTitle]);

  const campaignPath = `/c/${encodeURIComponent(result.slug || slug)}`;
  const backState: CampaignReturnState = { emailConfirmed: result.outcome === 'success' };

  const requestNewLink = async () => {
    if (requesting || countdown.waiting) return;
    const token = loadParticipantToken(result.slug || slug);
    if (!token) {
      // Link opened on another device: the campaign page signs the participant in again.
      navigate(campaignPath);
      return;
    }
    setRequesting(true);
    setRequestLine(null);
    try {
      const answer = await publicService.sendConfirmation(token);
      if (!mountedRef.current) return;
      if (answer.sucesso) {
        const text = t('confirmEmail.newSentNoValue');
        setRequestLine({ tone: 'success', text });
        countdown.start(RESEND_WAIT_SECONDS);
        announce(text);
      } else if (answer.code === 'EMAIL_ALREADY_CONFIRMED') {
        setResult((prev) => ({ ...prev, outcome: 'success', earned: 0 }));
      } else if (answer.code === 'CONFIRMATION_RATE_LIMITED') {
        const seconds = answer.retryAfterSeconds && answer.retryAfterSeconds > 0 ? answer.retryAfterSeconds : RESEND_WAIT_SECONDS;
        const text = t('confirmEmail.waitToRequest', { count: seconds });
        setRequestLine({ tone: 'limit', text });
        countdown.start(seconds);
        announce(text);
      } else if (answer.code === 'client_not_found' || answer.code === 'EMAIL_REQUIRED') {
        navigate(campaignPath);
      } else {
        const text = t('entryMethod.errors.network');
        setRequestLine({ tone: 'error', text });
        announce(text);
      }
    } catch (err) {
      if (!mountedRef.current) return;
      const apiError = err instanceof ApiError ? err : null;
      const limited = apiError !== null && apiError.status === 429;
      const seconds = apiError?.retryAfterSeconds ?? RESEND_WAIT_SECONDS;
      const text = limited ? t('confirmEmail.waitToRequest', { count: seconds }) : t('entryMethod.errors.network');
      setRequestLine({ tone: limited ? 'limit' : 'error', text });
      if (limited) countdown.start(seconds);
      announce(text);
    } finally {
      if (mountedRef.current) setRequesting(false);
    }
  };

  const blocked = requesting || countdown.waiting;
  const requestButton = (variant: 'accent' | 'outline') => (
    <Button
      key="request"
      variant={variant}
      fullWidth
      className="min-h-12 aria-disabled:pointer-events-auto aria-disabled:cursor-default aria-disabled:opacity-100"
      aria-disabled={blocked || undefined}
      aria-busy={requesting || undefined}
      aria-describedby="confirm-request-wait"
      leftIcon={<FontAwesomeIcon icon={faPaperPlane} aria-hidden="true" />}
      onClick={() => { void requestNewLink(); }}
    >
      {requesting ? t('confirmEmail.requesting') : t('confirmEmail.requestNew')}
    </Button>
  );

  const backButton = (variant: 'accent' | 'outline') => (
    <Link
      key="back"
      to={campaignPath}
      state={backState}
      className={buttonClasses({ variant, fullWidth: true, className: 'min-h-12' })}
    >
      <FontAwesomeIcon icon={faArrowLeft} aria-hidden="true" />
      {t('confirmEmail.backToCampaign')}
    </Link>
  );

  const text = (() => {
    switch (result.outcome) {
      case 'success':
        if (result.earned > 0) {
          return t('confirmEmail.successPoints', {
            count: result.earned,
            earned: result.earned,
            total: result.total ?? result.earned,
            campaign: campaignTitle || t('confirmEmail.thisCampaign'),
          });
        }
        return t('confirmEmail.successNoPoints', { campaign: campaignTitle || t('confirmEmail.thisCampaign') });
      case 'expired': return t('confirmEmail.expiredText');
      case 'used': return t('confirmEmail.usedText');
      case 'invalid': return t('confirmEmail.invalidText');
      case 'error': return t('entryMethod.errors.network');
      default: return null;
    }
  })();

  const actions = (() => {
    switch (result.outcome) {
      case 'success': return [backButton('accent')];
      case 'expired':
      case 'invalid': return [requestButton('accent'), backButton('outline')];
      case 'used': return [backButton('accent'), requestButton('outline')];
      case 'error':
        return [
          <Button
            key="retry"
            variant="accent"
            fullWidth
            className="min-h-12"
            leftIcon={<FontAwesomeIcon icon={faRotateRight} aria-hidden="true" />}
            onClick={() => { void confirm(); }}
          >
            {t('confirmEmail.retry')}
          </Button>,
          backButton('outline'),
        ];
      default: return null;
    }
  })();

  // Logo = the brand logo only (feature 015, R7).
  const logoSrc = campaignLogoSrc(campaign);
  const showsRequest = result.outcome === 'expired' || result.outcome === 'invalid' || result.outcome === 'used';

  return (
    <div
      className="flex min-h-dvh flex-col bg-background text-foreground"
      {...(campaign ? campaignThemeAttributes(campaign.themePrimaryColor, campaign.themeBgColor) : {})}
    >
      <main id="main" className="mx-auto w-full max-w-md flex-1 px-4 py-10">
        <Card className="flex flex-col gap-5 bg-surface p-4 sm:p-6">
          {campaign && (
            <div className="flex min-w-0 items-center gap-3 border-b border-border pb-4">
              {logoSrc ? (
                <img src={logoSrc} alt="" className="size-10 shrink-0 rounded-md object-contain" />
              ) : (
                <span
                  aria-hidden="true"
                  className="grid size-10 shrink-0 place-items-center rounded-full bg-accent font-display text-lg font-bold text-accent-foreground"
                >
                  {campaignTitle.charAt(0).toUpperCase()}
                </span>
              )}
              {/* Feature 014 (brands.md §10.1): "por {marca}" under the title. */}
              <div className="min-w-0">
                <p className="truncate font-display text-lg font-bold">{campaignTitle}</p>
                {campaign.brand?.name && (
                  <p className="truncate text-xs text-muted-foreground">{t('public.brand.by', { brand: campaign.brand.name })}</p>
                )}
              </div>
            </div>
          )}

          <ConfirmationResult
            ref={titleRef}
            outcome={result.outcome}
            loadingText={t('confirmEmail.loading')}
            title={stateTitle}
            actions={actions}
          >
            {text && <p>{text}</p>}
          </ConfirmationResult>

          {showsRequest && (
            // Announced through the polite region below (not live here: no double announcement).
            <div className="flex flex-col gap-1 empty:hidden">
              {requestLine && (
                <p
                  className={cn(
                    'flex items-start gap-2 rounded-md px-3 py-2.5 text-sm text-foreground',
                    requestLine.tone === 'success' ? 'bg-success-subtle' : 'bg-surface-2',
                  )}
                >
                  <FontAwesomeIcon
                    icon={requestLine.tone === 'success' ? faCircleCheck : faClock}
                    className={cn('mt-0.5', requestLine.tone === 'success' ? 'text-success' : 'text-warning')}
                    aria-hidden="true"
                  />
                  <span>{requestLine.text}</span>
                </p>
              )}
            </div>
          )}
          <p id="confirm-request-wait" className="text-center text-sm tabular-nums text-muted-foreground empty:hidden">
            {showsRequest && countdown.waiting ? t('entryMethod.confirmEmail.wait', { count: countdown.remaining }) : ''}
          </p>
          <p className="sr-only" aria-live="polite" aria-atomic="true">{notice}</p>
        </Card>
      </main>
    </div>
  );
};

export default ConfirmParticipantEmailPage;
