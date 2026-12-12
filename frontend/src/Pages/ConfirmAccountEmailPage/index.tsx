import { useCallback, useEffect, useRef, useState, type ReactNode } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { pendingInvitePath } from '../../Services/pendingInvite';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faArrowRight, faCircleCheck, faCircleExclamation, faClock, faPaperPlane, faRightToBracket, faRotateRight,
} from '@fortawesome/free-solid-svg-icons';
import { useAuth } from '../../hooks/useAuth';
import { RESEND_WAIT_SECONDS, formatWait, useResendCountdown } from '../../hooks/useResendCountdown';
import BrandLogo from '../../Components/BrandLogo';
import ConfirmationResult, { confirmationOutcomeOf, type ConfirmationOutcome } from '../../Components/ConfirmationResult';
import { Button, Card, CardContent, PageContainer, buttonClasses, cn } from '../../Components/ui';
import ConfirmEmailRequiredPage from '../ConfirmEmailRequiredPage';

type RequestLine = { tone: 'success' | 'limit' | 'error'; text: string } | null;

const LINE_LOOKS = {
  success: { icon: faCircleCheck, className: 'text-success', box: 'bg-success-subtle' },
  limit: { icon: faClock, className: 'text-warning', box: 'bg-surface-2' },
  error: { icon: faCircleExclamation, className: 'text-danger', box: 'bg-surface-2' },
} as const;

/** Login with the return to the panel (`returnUrl`, the query of LoginPage). */
const LOGIN_TO_PANEL = `/account/login?returnUrl=${encodeURIComponent('/campaigns')}`;

/**
 * `/account/confirm-email?code=` (components.md §35.2): public route (signed in or not) that confirms
 * the organizer's e-mail once (guarded against StrictMode). Signed in, the session turns confirmed
 * and the panel notice goes away; "Pedir novo link" calls `resend-confirmation`. Signed out, the
 * page offers "Entrar".
 */
const ConfirmAccountEmailPage = () => {
  const { t } = useTranslation();
  const [searchParams] = useSearchParams();
  const code = (searchParams.get('code') ?? '').trim();
  const { isAuthenticated, confirmEmail, resendConfirmation } = useAuth();
  const navigate = useNavigate();

  const [outcome, setOutcome] = useState<ConfirmationOutcome>(code ? 'loading' : 'invalid');
  const [requesting, setRequesting] = useState(false);
  const [requestLine, setRequestLine] = useState<RequestLine>(null);
  const [notice, setNotice] = useState('');
  const titleRef = useRef<HTMLHeadingElement>(null);
  const confirmedCodeRef = useRef<string | null>(null);
  const mountedRef = useRef(true);

  useEffect(() => {
    mountedRef.current = true;
    return () => { mountedRef.current = false; };
  }, []);

  const announce = (text: string) => setNotice((prev) => (prev === text ? `${text} ` : text));

  const countdown = useResendCountdown({
    onWait: (seconds) => announce(t('auth.confirmEmail.announceWait', { count: seconds })),
    onReady: () => announce(t('auth.confirmEmail.ready')),
  });

  const confirm = useCallback(async () => {
    setOutcome('loading');
    const result = await confirmEmail(code);
    if (!mountedRef.current) return;
    if (result.sucesso) setOutcome('success');
    else if (result.status === 400 && result.code) setOutcome(confirmationOutcomeOf(result.code));
    else if (result.status === 400) setOutcome('invalid');
    else setOutcome('error');
  }, [code, confirmEmail]);

  // One call per code: the effect runs twice under StrictMode.
  useEffect(() => {
    if (!code || confirmedCodeRef.current === code) return;
    confirmedCodeRef.current = code;
    void confirm();
  }, [code, confirm]);

  useEffect(() => {
    if (outcome !== 'loading') titleRef.current?.focus();
  }, [outcome]);

  // Confirmed with a session and a team invite kept in this browser: straight back to the invite.
  useEffect(() => {
    if (!isAuthenticated || (outcome !== 'success' && outcome !== 'used')) return;
    const invite = pendingInvitePath();
    if (invite) navigate(invite, { replace: true });
  }, [isAuthenticated, outcome, navigate]);

  const title = (() => {
    switch (outcome) {
      case 'success': return t('confirmEmail.successTitle');
      case 'expired': return t('confirmEmail.expiredTitle');
      case 'used': return t('confirmEmail.usedTitle');
      case 'invalid': return t('confirmEmail.invalidTitle');
      case 'error': return t('confirmEmail.errorTitle');
      default: return '';
    }
  })();

  useEffect(() => {
    if (title) document.title = `${title} | Viralt`;
  }, [title]);

  const requestNewLink = async () => {
    if (requesting || countdown.waiting) return;
    setRequesting(true);
    setRequestLine(null);
    const result = await resendConfirmation();
    if (!mountedRef.current) return;
    setRequesting(false);
    if (result.ok) {
      const text = t('auth.confirmEmail.resent');
      setRequestLine({ tone: 'success', text });
      countdown.start(RESEND_WAIT_SECONDS);
      announce(text);
    } else if (result.code === 'EMAIL_ALREADY_CONFIRMED') {
      setOutcome('success');
    } else if (result.code === 'CONFIRMATION_RATE_LIMITED') {
      const seconds = result.retryAfterSeconds && result.retryAfterSeconds > 0 ? result.retryAfterSeconds : RESEND_WAIT_SECONDS;
      const text = t('auth.errors.CONFIRMATION_RATE_LIMITED', { time: formatWait(t, seconds) });
      setRequestLine({ tone: 'limit', text });
      countdown.start(seconds);
      announce(text);
    } else {
      const text = t('auth.confirmEmail.resendFailed');
      setRequestLine({ tone: 'error', text });
      announce(text);
    }
  };

  const panelLink = (variant: 'primary' | 'outline') => (
    <Link key="panel" to="/campaigns" className={buttonClasses({ variant, fullWidth: true, className: 'min-h-12' })}>
      <FontAwesomeIcon icon={faArrowRight} aria-hidden="true" />
      {t('auth.confirmEmail.goToPanel')}
    </Link>
  );

  const loginLink = (labelKey: string, to = '/account/login') => (
    <Link key="login" to={to} className={buttonClasses({ variant: 'primary', fullWidth: true, className: 'min-h-12' })}>
      <FontAwesomeIcon icon={faRightToBracket} aria-hidden="true" />
      {t(labelKey)}
    </Link>
  );

  const blocked = requesting || countdown.waiting;
  const requestButton = (
    <Button
      key="request"
      variant="primary"
      fullWidth
      className="min-h-12 aria-disabled:pointer-events-auto aria-disabled:cursor-default aria-disabled:opacity-100"
      aria-disabled={blocked || undefined}
      aria-busy={requesting || undefined}
      aria-describedby="account-confirm-wait"
      leftIcon={<FontAwesomeIcon icon={faPaperPlane} aria-hidden="true" />}
      onClick={() => { void requestNewLink(); }}
    >
      {requesting ? t('confirmEmail.requesting') : t('confirmEmail.requestNew')}
    </Button>
  );

  const view = ((): { text: string | null; actions: ReactNode[] | null } => {
    switch (outcome) {
      case 'success':
        return isAuthenticated
          ? { text: t('auth.confirmEmail.successLogged'), actions: [panelLink('primary')] }
          : { text: t('auth.confirmEmail.successGuest'), actions: [loginLink('auth.confirmEmail.login')] };
      case 'expired':
        return isAuthenticated
          ? { text: t('confirmEmail.expiredText'), actions: [requestButton, panelLink('outline')] }
          : { text: t('auth.confirmEmail.expiredGuest'), actions: [loginLink('auth.confirmEmail.loginToRequest', LOGIN_TO_PANEL)] };
      case 'used':
        return {
          text: t('confirmEmail.usedText'),
          actions: [isAuthenticated ? panelLink('primary') : loginLink('auth.confirmEmail.login')],
        };
      case 'invalid':
        return isAuthenticated
          ? { text: t('confirmEmail.invalidText'), actions: [requestButton, panelLink('outline')] }
          : { text: t('auth.confirmEmail.invalidGuest'), actions: [loginLink('auth.confirmEmail.loginToRequest', LOGIN_TO_PANEL)] };
      case 'error':
        return {
          text: t('auth.confirmEmail.confirmFailed'),
          actions: [
            <Button
              key="retry"
              variant="primary"
              fullWidth
              className="min-h-12"
              leftIcon={<FontAwesomeIcon icon={faRotateRight} aria-hidden="true" />}
              onClick={() => { void confirm(); }}
            >
              {t('confirmEmail.retry')}
            </Button>,
          ],
        };
      default:
        return { text: null, actions: null };
    }
  })();

  const showsRequest = isAuthenticated && (outcome === 'expired' || outcome === 'invalid');

  return (
    <PageContainer variant="narrow">
      <Card as="section" aria-label={t('auth.confirmEmail.pageLabel')}>
        <CardContent className="flex flex-col gap-5">
          <BrandLogo className="mx-auto h-10" />
          <ConfirmationResult
            ref={titleRef}
            outcome={outcome}
            loadingText={t('confirmEmail.loading')}
            title={title}
            actions={view.actions}
          >
            {view.text && <p>{view.text}</p>}
          </ConfirmationResult>
          {showsRequest && requestLine && (
            <p className={cn('flex items-start gap-2 rounded-md px-3 py-2.5 text-sm font-semibold text-foreground', LINE_LOOKS[requestLine.tone].box)}>
              <FontAwesomeIcon icon={LINE_LOOKS[requestLine.tone].icon} className={cn('mt-0.5', LINE_LOOKS[requestLine.tone].className)} aria-hidden="true" />
              <span>{requestLine.text}</span>
            </p>
          )}
          <p id="account-confirm-wait" className="text-center text-sm tabular-nums text-muted-foreground empty:hidden">
            {showsRequest && countdown.waiting
              ? countdown.remaining > RESEND_WAIT_SECONDS
                ? t('auth.confirmEmail.availableIn', { time: formatWait(t, countdown.remaining) })
                : t('auth.confirmEmail.wait', { count: countdown.remaining })
              : ''}
          </p>
          <p className="sr-only" aria-live="polite" aria-atomic="true">{notice}</p>
        </CardContent>
      </Card>
    </PageContainer>
  );
};

/**
 * `/account/confirm-email` has two modes (feature 016, docs/design/teams.md §4): with `?code=` it is
 * the landing of the confirmation link (above); without it, the block page of an account whose
 * e-mail is not confirmed (`ConfirmEmailRequiredPage`).
 */
const ConfirmAccountEmailRoute = () => {
  const [searchParams] = useSearchParams();
  const code = (searchParams.get('code') ?? '').trim();
  return code ? <ConfirmAccountEmailPage /> : <ConfirmEmailRequiredPage />;
};

export default ConfirmAccountEmailRoute;
