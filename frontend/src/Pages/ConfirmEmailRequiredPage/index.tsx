import { useEffect, useRef, useState } from 'react';
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCircleCheck, faEnvelopeOpenText, faPaperPlane } from '@fortawesome/free-solid-svg-icons';
import { useAuth } from '../../hooks/useAuth';
import { RESEND_WAIT_SECONDS, useResendCountdown } from '../../hooks/useResendCountdown';
import { BOLD_MARK, withBoldValue } from '../../Components/EmailConfirmationBanner';
import { safeReturnUrl } from '../../Components/accountMessages';
import { LOGIN_PATH } from '../../Services/apiHelpers';
import { afterAuthPath } from '../../Services/pendingInvite';
import { Alert, Button, Card, CardContent, PageContainer, cn, textLinkClasses } from '../../Components/ui';

type ResendLine = { variant: 'success' | 'warning' | 'danger'; text: string } | null;

/** `m:ss` of the "Reenviar em 0:59" countdown. */
const clock = (seconds: number): string => {
  const value = Math.max(0, Math.ceil(seconds));
  return `${Math.floor(value / 60)}:${String(value % 60).padStart(2, '0')}`;
};

/**
 * `/account/confirm-email` without `?code=` (feature 016, docs/design/teams.md §4): the account
 * e-mail is not confirmed, so the panel is blocked. Re-send the link, "Já confirmei" (reloads
 * `GET /me`, also when the tab gets the focus back), fix the e-mail or sign out. Once confirmed it
 * goes to `returnUrl`; signed out it goes to the login.
 */
const ConfirmEmailRequiredPage = () => {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const returnUrl = safeReturnUrl(searchParams.get('returnUrl'));
  const { isAuthenticated, emailConfirmed, user, resendConfirmation, loadProfile, logout } = useAuth();

  const [sending, setSending] = useState(false);
  const [resendLine, setResendLine] = useState<ResendLine>(null);
  const [checking, setChecking] = useState(false);
  const [checked, setChecked] = useState(false);
  const [notice, setNotice] = useState('');
  const mountedRef = useRef(true);
  const confirmedRef = useRef(false);

  const countdown = useResendCountdown({ onReady: () => setNotice(t('confirmGate.resend')) });

  useEffect(() => {
    mountedRef.current = true;
    return () => { mountedRef.current = false; };
  }, []);

  useEffect(() => {
    const site = import.meta.env.VITE_WEBSITE_NAME || 'Viralt';
    document.title = `${t('confirmGate.title')} | ${site}`;
  }, [t]);

  // Confirmed (here, in another tab or by "Já confirmei"): back to where the organizer was going.
  useEffect(() => {
    if (!isAuthenticated || !emailConfirmed || confirmedRef.current) return;
    confirmedRef.current = true;
    if (checked) toast.success(t('confirmGate.confirmed'));
    // A team invite kept by /invite/:token in this browser wins over the panel target.
    navigate(afterAuthPath(returnUrl), { replace: true });
  }, [isAuthenticated, emailConfirmed, checked, navigate, returnUrl, t]);

  // Back to the tab (after opening the e-mail): ask the server again, no polling.
  useEffect(() => {
    if (!isAuthenticated) return undefined;
    const onVisible = (): void => {
      if (document.visibilityState === 'visible') void loadProfile();
    };
    document.addEventListener('visibilitychange', onVisible);
    return () => document.removeEventListener('visibilitychange', onVisible);
  }, [isAuthenticated, loadProfile]);

  if (!isAuthenticated) {
    return <Navigate to={LOGIN_PATH} replace />;
  }

  const email = user?.email ?? '';

  const resend = async (): Promise<void> => {
    if (sending || countdown.waiting) return;
    setSending(true);
    setResendLine(null);
    const outcome = await resendConfirmation();
    if (!mountedRef.current) return;
    setSending(false);
    if (outcome.ok) {
      const text = t('confirmGate.resent', { email });
      setResendLine({ variant: 'success', text });
      setNotice(text);
      countdown.start(RESEND_WAIT_SECONDS);
      return;
    }
    // EMAIL_ALREADY_CONFIRMED: the AuthProvider marks the session confirmed and the effect leaves.
    if (outcome.code === 'EMAIL_ALREADY_CONFIRMED') return;
    if (outcome.code === 'CONFIRMATION_RATE_LIMITED' || outcome.rateLimited) {
      const seconds = outcome.retryAfterSeconds && outcome.retryAfterSeconds > 0 ? outcome.retryAfterSeconds : RESEND_WAIT_SECONDS;
      setResendLine({ variant: 'warning', text: t('confirmGate.tooMany') });
      countdown.start(seconds);
      return;
    }
    setResendLine({ variant: 'danger', text: t('confirmGate.resendFailed') });
  };

  const checkAgain = async (): Promise<void> => {
    if (checking) return;
    setChecking(true);
    setChecked(false);
    await loadProfile();
    if (!mountedRef.current) return;
    setChecking(false);
    setChecked(true);
  };

  const signOut = (): void => {
    logout();
    navigate(LOGIN_PATH, { replace: true });
  };

  const blocked = sending || countdown.waiting;

  return (
    <PageContainer variant="narrow" className="py-12">
      <Card as="section" aria-labelledby="confirm-gate-title">
        <CardContent className="flex flex-col gap-5 p-6 text-center sm:p-8">
          <FontAwesomeIcon icon={faEnvelopeOpenText} className="mx-auto size-12 text-secondary" aria-hidden="true" />
          <div className="flex flex-col gap-2">
            <h1 id="confirm-gate-title" tabIndex={-1} className="font-display text-2xl font-bold focus:outline-none">
              {t('confirmGate.title')}
            </h1>
            <p className="break-words text-sm text-muted-foreground">
              {withBoldValue(t('confirmGate.text', { email: BOLD_MARK }), email)}
            </p>
          </div>

          {resendLine && (
            <Alert variant={resendLine.variant} className="text-left" announce={resendLine.variant === 'danger'}>
              {resendLine.text}
            </Alert>
          )}
          {checked && !emailConfirmed && (
            <Alert variant="info" className="text-left">{t('confirmGate.notYet')}</Alert>
          )}

          <div className="flex flex-col gap-3">
            <Button
              variant="primary"
              fullWidth
              className="aria-disabled:pointer-events-auto aria-disabled:cursor-default"
              aria-disabled={blocked || undefined}
              aria-busy={sending || undefined}
              leftIcon={<FontAwesomeIcon icon={faPaperPlane} aria-hidden="true" />}
              onClick={() => { void resend(); }}
            >
              {sending
                ? t('confirmGate.resending')
                : countdown.waiting
                  ? t('confirmGate.resendIn', { time: clock(countdown.remaining) })
                  : t('confirmGate.resend')}
            </Button>
            <Button
              variant="outline"
              fullWidth
              loading={checking}
              loadingText={t('confirmGate.checking')}
              leftIcon={<FontAwesomeIcon icon={faCircleCheck} aria-hidden="true" />}
              onClick={() => { void checkAgain(); }}
            >
              {t('confirmGate.alreadyConfirmed')}
            </Button>
          </div>

          <p className="flex flex-wrap items-center justify-center gap-x-3 gap-y-1 text-sm">
            <Link to="/account/edit-account" className={cn(textLinkClasses, 'inline-flex min-h-11 items-center')}>
              {t('confirmGate.fixEmail')}
            </Link>
            <span aria-hidden="true" className="text-muted-foreground">·</span>
            <button type="button" onClick={signOut} className={cn(textLinkClasses, 'inline-flex min-h-11 items-center')}>
              {t('confirmGate.logout')}
            </button>
          </p>

          <p className="text-xs text-muted-foreground">{t('confirmGate.campaignsLive')}</p>
          <p className="sr-only" aria-live="polite" aria-atomic="true">{notice}</p>
        </CardContent>
      </Card>
    </PageContainer>
  );
};

export default ConfirmEmailRequiredPage;
