import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faUserPlus } from '@fortawesome/free-solid-svg-icons';
import { useAuth } from '../hooks/useAuth';
import { useTeam } from '../hooks/useTeam';
import { useBrand } from '../hooks/useBrand';
import { ApiError, parseUtcDate } from '../Services/apiHelpers';
import { clearPendingInvite } from '../Services/pendingInvite';
import { toLocale } from '../Pages/AccessTokenPage/accessTokenFormat';
import type { PendingTeamInvite } from '../types/team';
import { Alert, Button } from './ui';

/** Invites hidden by "Agora não" in this browser session (tab). */
export const DISMISSED_INVITES_KEY = 'viralt:dismissedTeamInvites';

const readDismissed = (): number[] => {
  try {
    const raw = window.sessionStorage.getItem(DISMISSED_INVITES_KEY);
    const value: unknown = raw ? JSON.parse(raw) : [];
    return Array.isArray(value) ? value.filter((item): item is number => typeof item === 'number') : [];
  } catch {
    return [];
  }
};

const writeDismissed = (ids: number[]): void => {
  try { window.sessionStorage.setItem(DISMISSED_INVITES_KEY, JSON.stringify(ids)); } catch { /* ignore */ }
};

const formatDate = (value: string, locale: string): string => {
  const time = parseUtcDate(value);
  if (!value || Number.isNaN(time)) return '';
  return new Intl.DateTimeFormat(locale, { dateStyle: 'short' }).format(new Date(time));
};

/**
 * Panel notice of team invites pending for the account e-mail (`GET api/TeamInvite/pending`, feature
 * 016 fix): works on any device, without the invite link. Only for a session with a confirmed e-mail;
 * a failure to load shows nothing. "Aceitar convite" joins the team, "Agora não" hides it for the
 * browser session.
 */
const PendingTeamInvites = () => {
  const { t, i18n } = useTranslation();
  const { isAuthenticated, emailConfirmed, user } = useAuth();
  const { pendingInvites, acceptPendingInvite, loadPendingInvites, dismissPendingInvite, loadMemberships } = useTeam();
  const { loadBrands } = useBrand();
  const [dismissed, setDismissed] = useState<number[]>(readDismissed);
  const [busyId, setBusyId] = useState<number | null>(null);
  const loadedForRef = useRef<number | null>(null);
  const regionRef = useRef<HTMLElement>(null);

  const enabled = isAuthenticated && emailConfirmed && !!user;
  const userId = user?.userId ?? null;

  // One request per signed-in user (StrictMode and route changes do not repeat it).
  useEffect(() => {
    if (!enabled || userId === null) { loadedForRef.current = null; return; }
    if (loadedForRef.current === userId) return;
    loadedForRef.current = userId;
    void loadPendingInvites();
  }, [enabled, userId, loadPendingInvites]);

  const visible = enabled ? pendingInvites.filter((invite) => !dismissed.includes(invite.inviteId)) : [];
  if (visible.length === 0) return null;

  const locale = toLocale(i18n.resolvedLanguage || i18n.language);

  /** The notice is about to disappear: keep the keyboard user in the page. */
  const focusMain = (): void => {
    if (regionRef.current?.contains(document.activeElement)) document.getElementById('main')?.focus();
  };

  const hide = (invite: PendingTeamInvite): void => {
    const next = [...dismissed, invite.inviteId];
    setDismissed(next);
    writeDismissed(next);
    focusMain();
  };

  const accept = async (invite: PendingTeamInvite): Promise<void> => {
    if (busyId !== null) return;
    setBusyId(invite.inviteId);
    try {
      const result = await acceptPendingInvite(invite.inviteId);
      if (!result.sucesso) {
        toast.error(t('invite.pending.failed'));
        return;
      }
      // The same invite may also be kept by /invite/:token in this browser.
      clearPendingInvite();
      focusMain();
      toast.success(t('invite.accepted', { owner: result.ownerName || invite.ownerName }));
      await Promise.allSettled([loadMemberships(), loadBrands()]);
    } catch (err) {
      const code = err instanceof ApiError ? err.code : null;
      switch (code) {
        case 'ALREADY_MEMBER':
          toast.info(t('invite.errors.ALREADY_MEMBER.title'));
          await Promise.allSettled([loadMemberships(), loadBrands()]);
          break;
        case 'CANNOT_JOIN_OWN_TEAM':
        case 'INVITE_EMAIL_MISMATCH':
          toast.error(t(`invite.errors.${code}.title`));
          break;
        case 'INVITE_INVALID':
          toast.error(t('invite.state.invalidTitle'));
          break;
        case 'PLAN_LIMIT_REACHED':
          // Feature 017: the owner's plan has no team; the invite stays (it works after an upgrade).
          toast.error(`${t('invite.errors.TEAM_NOT_INCLUDED.title')}. ${t('invite.errors.TEAM_NOT_INCLUDED.text', { owner: invite.ownerName })}`);
          break;
        default:
          toast.error(t('invite.pending.failed'));
      }
      if (code && code !== 'PLAN_LIMIT_REACHED') {
        dismissPendingInvite(invite.inviteId);
        focusMain();
      }
    } finally {
      setBusyId(null);
    }
  };

  return (
    <section ref={regionRef} aria-label={t('invite.pending.region')} className="mx-auto flex w-full max-w-7xl flex-col gap-3 px-4 pt-6 sm:px-6 lg:px-8">
      {visible.map((invite) => {
        const date = formatDate(invite.expiresAt, locale);
        const busy = busyId === invite.inviteId;
        return (
          <Alert
            key={invite.inviteId}
            variant="info"
            title={t('invite.pending.title', { owner: invite.ownerName })}
            action={
              <>
                <Button
                  size="sm"
                  variant="primary"
                  loading={busy}
                  loadingText={t('invite.pending.accepting')}
                  disabled={busyId !== null && !busy}
                  leftIcon={<FontAwesomeIcon icon={faUserPlus} aria-hidden="true" />}
                  onClick={() => { void accept(invite); }}
                >
                  {t('invite.pending.accept')}
                </Button>
                <Button
                  size="sm"
                  variant="ghost"
                  disabled={busy}
                  aria-label={t('invite.pending.laterLabel', { owner: invite.ownerName })}
                  onClick={() => { hide(invite); }}
                >
                  {t('invite.pending.later')}
                </Button>
              </>
            }
          >
            {date ? t('invite.pending.text', { date }) : t('invite.subtitle')}
          </Alert>
        );
      })}
    </section>
  );
};

export default PendingTeamInvites;
