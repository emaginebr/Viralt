import { useCallback, useEffect, useRef, useState, type ReactNode } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faBan, faCircleCheck, faClock, faLinkSlash, faRightToBracket, faUserPlus, type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { useAuth } from '../../hooks/useAuth';
import { useTeam } from '../../hooks/useTeam';
import { ApiError, LOGIN_PATH, isPlanLimitError } from '../../Services/apiHelpers';
import { clearPendingInvite, savePendingInvite } from '../../Services/pendingInvite';
import {
  Alert, Avatar, Button, Card, CardContent, PageContainer, Skeleton, SkeletonGroup, buttonClasses, cn, textLinkClasses,
} from '../../Components/ui';
import type { InvitePreview } from '../../types/team';

type PreviewState =
  | { kind: 'loading' }
  | { kind: 'invalid' }
  | { kind: 'error' }
  | { kind: 'ready'; preview: InvitePreview };

/** Refusals of the accept with their own text (docs/design/teams.md §3.2). */
type AcceptError = 'INVITE_EMAIL_MISMATCH' | 'ALREADY_MEMBER' | 'CANNOT_JOIN_OWN_TEAM' | 'TEAM_NOT_INCLUDED' | 'INVITE_INVALID' | 'generic';

const ACCEPT_ERRORS = new Set<string>(['INVITE_EMAIL_MISMATCH', 'ALREADY_MEMBER', 'CANNOT_JOIN_OWN_TEAM', 'INVITE_INVALID']);

/** Refusals after which the invite kept in this browser (`viralt:pendingInvite`) is dropped. */
const CLEAR_PENDING_ERRORS = new Set<string>(['ALREADY_MEMBER', 'CANNOT_JOIN_OWN_TEAM', 'INVITE_INVALID']);

/**
 * `/invite/:token` (feature 016, docs/design/teams.md §3): public preview of a team invite. Signed
 * out it offers sign-in / sign-up coming back here; signed in with an unconfirmed e-mail it asks for
 * the confirmation; confirmed it accepts and goes to `/brands`.
 */
const InviteAcceptPage = () => {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { token = '' } = useParams<{ token: string }>();
  const { isAuthenticated, emailConfirmed, user, logout, loadProfile, resendConfirmation } = useAuth();
  const { getInvitePreview, acceptInvite } = useTeam();

  const [state, setState] = useState<PreviewState>({ kind: 'loading' });
  const [accepting, setAccepting] = useState(false);
  const [acceptError, setAcceptError] = useState<AcceptError | null>(null);
  const [confirmLine, setConfirmLine] = useState<string | null>(null);
  const [checking, setChecking] = useState(false);
  const alertRef = useRef<HTMLDivElement>(null);
  const loadedTokenRef = useRef<string | null>(null);

  const returnPath = `/invite/${encodeURIComponent(token)}`;

  const load = useCallback(async (): Promise<void> => {
    setState({ kind: 'loading' });
    try {
      const result = await getInvitePreview(token);
      setState(result.preview ? { kind: 'ready', preview: result.preview } : { kind: 'invalid' });
    } catch (err) {
      setState(err instanceof ApiError && (err.status === 404 || err.code === 'INVITE_INVALID') ? { kind: 'invalid' } : { kind: 'error' });
    }
  }, [getInvitePreview, token]);

  // One request per token (StrictMode runs effects twice).
  useEffect(() => {
    if (loadedTokenRef.current === token) return;
    loadedTokenRef.current = token;
    void load();
  }, [load, token]);

  useEffect(() => {
    const site = import.meta.env.VITE_WEBSITE_NAME || 'Viralt';
    document.title = `${t('invite.pageTitle')} | ${site}`;
  }, [t]);

  useEffect(() => {
    if (acceptError) alertRef.current?.focus();
  }, [acceptError]);

  const preview = state.kind === 'ready' ? state.preview : null;
  const owner = preview?.ownerName ?? '';
  const previewStatus = preview?.status ?? null;

  // Keep the invite in this browser while it cannot be accepted yet (signed out / e-mail not
  // confirmed) so that login and the e-mail confirmation bring the user back here; drop it when
  // the invite can no longer be accepted.
  useEffect(() => {
    if (state.kind === 'invalid') { clearPendingInvite(token); return; }
    if (!previewStatus) return;
    if (previewStatus !== 'pending') { clearPendingInvite(token); return; }
    if (!isAuthenticated || !emailConfirmed) savePendingInvite(token);
  }, [state.kind, previewStatus, isAuthenticated, emailConfirmed, token]);

  const dismiss = (): void => {
    clearPendingInvite(token);
    navigate(isAuthenticated ? '/campaigns' : '/', { replace: true });
  };

  const accept = async (): Promise<void> => {
    if (accepting) return;
    setAccepting(true);
    setAcceptError(null);
    try {
      const result = await acceptInvite(token);
      if (!result.sucesso) {
        setAccepting(false);
        setAcceptError('generic');
        return;
      }
      clearPendingInvite();
      toast.success(t('invite.accepted', { owner: result.ownerName || owner }));
      navigate('/brands', { replace: true });
    } catch (err) {
      setAccepting(false);
      const code = err instanceof ApiError ? err.code : null;
      // EMAIL_NOT_CONFIRMED: the session turns unconfirmed and the page shows that state.
      if (code === 'EMAIL_NOT_CONFIRMED') return;
      if (code && CLEAR_PENDING_ERRORS.has(code)) clearPendingInvite(token);
      // Feature 017: the owner's plan has no team → 403 PLAN_LIMIT_REACHED (limit: team).
      if (isPlanLimitError(err)) { setAcceptError('TEAM_NOT_INCLUDED'); return; }
      setAcceptError(code && ACCEPT_ERRORS.has(code) ? (code as AcceptError) : 'generic');
    }
  };

  const signOutTo = (target: string | null): void => {
    logout();
    setAcceptError(null);
    if (target) navigate(target);
  };

  const resend = async (): Promise<void> => {
    const outcome = await resendConfirmation();
    if (outcome.ok) setConfirmLine(t('invite.unconfirmed.resent'));
    else if (outcome.code === 'CONFIRMATION_RATE_LIMITED' || outcome.rateLimited) setConfirmLine(t('invite.unconfirmed.tooMany'));
    else if (outcome.code !== 'EMAIL_ALREADY_CONFIRMED') setConfirmLine(t('invite.unconfirmed.resendFailed'));
  };

  const checkConfirmed = async (): Promise<void> => {
    setChecking(true);
    await loadProfile();
    setChecking(false);
    setConfirmLine(t('invite.unconfirmed.notYet'));
  };

  const linkButton = (to: string, label: string, variant: 'primary' | 'outline', icon?: IconDefinition): ReactNode => (
    <Link to={to} className={buttonClasses({ variant, fullWidth: true })}>
      {icon && <FontAwesomeIcon icon={icon} aria-hidden="true" />}
      {label}
    </Link>
  );

  const stateView = (icon: IconDefinition, title: string, text: string | null, action: ReactNode, success = false): ReactNode => (
    <div className="flex flex-col items-center gap-3">
      <FontAwesomeIcon icon={icon} className={cn('size-10', success ? 'text-success' : 'text-muted-foreground')} aria-hidden="true" />
      <h1 className="font-display text-2xl font-bold">{title}</h1>
      {text && <p className="text-sm text-muted-foreground">{text}</p>}
      {action}
    </div>
  );

  const homeLink = <Link to="/" className={textLinkClasses}>{t('invite.goHome')}</Link>;

  const acceptErrorAlert = (): ReactNode => {
    if (!acceptError) return null;
    const definitive = acceptError !== 'generic';
    let title = t('invite.errors.generic');
    let text: string | null = null;
    let action: ReactNode = null;
    switch (acceptError) {
      case 'INVITE_EMAIL_MISMATCH':
        title = t('invite.errors.INVITE_EMAIL_MISMATCH.title');
        text = t('invite.errors.INVITE_EMAIL_MISMATCH.text', { emailHint: preview?.emailHint ?? '', email: user?.email ?? '' });
        action = (
          <Button variant="outline" size="sm" onClick={() => { signOutTo(`${LOGIN_PATH}?returnUrl=${encodeURIComponent(returnPath)}`); }}>
            {t('invite.errors.INVITE_EMAIL_MISMATCH.action')}
          </Button>
        );
        break;
      case 'ALREADY_MEMBER':
        title = t('invite.errors.ALREADY_MEMBER.title');
        action = <Link to="/brands" className={textLinkClasses}>{t('invite.goBrands')}</Link>;
        break;
      case 'CANNOT_JOIN_OWN_TEAM':
        title = t('invite.errors.CANNOT_JOIN_OWN_TEAM.title');
        text = t('invite.errors.CANNOT_JOIN_OWN_TEAM.text');
        action = <Link to="/team" className={textLinkClasses}>{t('invite.goTeam')}</Link>;
        break;
      case 'TEAM_NOT_INCLUDED':
        title = t('invite.errors.TEAM_NOT_INCLUDED.title');
        text = t('invite.errors.TEAM_NOT_INCLUDED.text', { owner });
        break;
      case 'INVITE_INVALID':
        title = t('invite.state.invalidTitle');
        text = t('invite.state.invalidText');
        break;
      default:
        break;
    }
    return (
      <div ref={alertRef} tabIndex={-1} className="text-left focus:outline-none" data-definitive={definitive || undefined}>
        <Alert variant="danger" title={title} action={action}>{text}</Alert>
      </div>
    );
  };

  const pendingContent = (): ReactNode => {
    if (!isAuthenticated) {
      return (
        <div className="flex flex-col gap-3">
          {linkButton(`${LOGIN_PATH}?returnUrl=${encodeURIComponent(returnPath)}`, t('invite.login'), 'primary', faRightToBracket)}
          {linkButton(`/account/new-account?returnUrl=${encodeURIComponent(returnPath)}`, t('invite.register'), 'outline', faUserPlus)}
          <p className="text-xs text-muted-foreground">{t('invite.returnHint')}</p>
        </div>
      );
    }
    if (!emailConfirmed) {
      return (
        <div className="flex flex-col gap-3 text-left">
          <Alert
            variant="warning"
            title={t('invite.unconfirmed.title')}
            action={
              <>
                <Button variant="outline" size="sm" onClick={() => { void resend(); }}>{t('invite.unconfirmed.resend')}</Button>
                <Button
                  variant="ghost"
                  size="sm"
                  loading={checking}
                  loadingText={t('confirmGate.checking')}
                  onClick={() => { void checkConfirmed(); }}
                >
                  {t('invite.unconfirmed.alreadyConfirmed')}
                </Button>
              </>
            }
          >
            {t('invite.unconfirmed.text', { email: user?.email ?? '' })}
          </Alert>
          {confirmLine && <p className="text-sm" aria-live="polite">{confirmLine}</p>}
        </div>
      );
    }
    const definitive = !!acceptError && acceptError !== 'generic';
    return (
      <div className="flex flex-col gap-3">
        {acceptErrorAlert()}
        <p className="text-sm">
          {t('invite.signedInAs', { name: user?.name ?? '', email: user?.email ?? '' })}
        </p>
        {!definitive && (
          <Button
            variant="primary"
            fullWidth
            loading={accepting}
            loadingText={t('invite.accepting')}
            onClick={() => { void accept(); }}
          >
            {t('invite.accept')}
          </Button>
        )}
        <button type="button" className={cn(textLinkClasses, 'self-center')} onClick={() => { signOutTo(null); }}>
          {t('invite.notYou')}
        </button>
      </div>
    );
  };

  let content: ReactNode;
  if (state.kind === 'loading') {
    content = (
      <SkeletonGroup className="flex flex-col items-center gap-3" label={t('invite.loading')}>
        <Skeleton className="size-24 rounded-full" />
        <Skeleton className="h-6 w-3/4" />
        <Skeleton className="h-4 w-1/2" />
      </SkeletonGroup>
    );
  } else if (state.kind === 'invalid') {
    content = stateView(faLinkSlash, t('invite.state.invalidTitle'), t('invite.state.invalidText'), homeLink);
  } else if (state.kind === 'error') {
    content = (
      <div className="flex flex-col gap-3">
        <Alert variant="danger">{t('invite.loadFailed')}</Alert>
        <Button variant="outline" onClick={() => { void load(); }}>{t('team.retry')}</Button>
      </div>
    );
  } else if (state.preview.status === 'expired') {
    content = stateView(faClock, t('invite.state.expiredTitle'), t('invite.state.askNew', { owner }), homeLink);
  } else if (state.preview.status === 'revoked') {
    content = stateView(faBan, t('invite.state.revokedTitle'), t('invite.state.askNew', { owner }), homeLink);
  } else if (state.preview.status === 'accepted') {
    content = stateView(
      faCircleCheck,
      t('invite.state.acceptedTitle'),
      null,
      isAuthenticated ? <Link to="/brands" className={textLinkClasses}>{t('invite.goBrands')}</Link> : homeLink,
      true,
    );
  } else {
    content = (
      <div className="flex flex-col gap-5">
        <div className="flex flex-col items-center gap-3">
          <Avatar name={owner} size="lg" />
          <h1 className="font-display text-2xl font-bold">{t('invite.title', { owner })}</h1>
          <p className="text-sm text-muted-foreground">{t('invite.subtitle')}</p>
          {state.preview.kind === 'email' && state.preview.emailHint && (
            <p className="break-all text-sm text-muted-foreground">{t('invite.forEmail', { email: state.preview.emailHint })}</p>
          )}
        </div>
        {pendingContent()}
        <button type="button" className={cn(textLinkClasses, 'inline-flex min-h-11 items-center self-center text-sm')} onClick={dismiss}>
          {t('invite.dismiss')}
        </button>
      </div>
    );
  }

  return (
    <PageContainer variant="narrow" className="py-12">
      <Card as="section" aria-label={t('invite.pageTitle')}>
        <CardContent className="p-6 text-center sm:p-8">{content}</CardContent>
      </Card>
    </PageContainer>
  );
};

export default InviteAcceptPage;
