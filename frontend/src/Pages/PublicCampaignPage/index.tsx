import { useEffect, useState, useCallback, useRef } from 'react';
import { useLocation, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { publicService, toLocalClientEntry } from '../../Services/publicService';
import {
  ApiError, buildReferralLink, loadParticipantHasEmail, loadParticipantReferralCode, loadParticipantToken,
  saveParticipantHasEmail, saveParticipantToken,
} from '../../Services/apiHelpers';
import type { CampaignInfo } from '../../types/campaign';
import type { PrizeInfo } from '../../types/prize';
import type { LeaderboardEntry, ClientEntry, MyInviteInfo, PublicWinner } from '../../Services/publicService';
import type {
  EmailInviteOutcome, EmailSendOutcome, EntryCompletionExtra, EntryCompletionOutcome, EntryMethodData,
  EntrySubmissionInput,
} from '../../types/campaignEntry';
import {
  DONE_STATES, getEntryMethodState, hasPendingMandatory, isCampaignEnded, isCampaignOpen,
  isEntryShownToParticipant, isInlineRefusal, latestCompletionValues, toCompletionOutcome,
} from '../../Services/entryMethodState';
import { getEntryActionKind } from '../../Services/entryActionCatalog';
import type { CampaignReturnState } from '../ConfirmParticipantEmailPage';
import { campaignLogoSrc, resolveImageSrc } from '../../Services/imageUrl';
import CampaignPageView from '../../Components/CampaignPageView';
import LanguageSelect from '../../Components/LanguageSelect';
import { brandLogoToneFor, campaignThemeAttributes } from '../../Components/campaignTheme';
import { MadeWithBrand } from '../../Components/BrandLogo';
import { Alert, PageContainer, Spinner, cn } from '../../Components/ui';
import CampaignBackground, { campaignBackgroundSrc } from '../../Components/CampaignBackground';
import { setMetaProperty } from '../../Services/metaTags';

/**
 * Public campaign page (`/c/:slug`): loads the data, keeps the participant state and renders the
 * shared `CampaignPageView` in `live` mode (research R11). The header, the skip link and the footer
 * stay here, outside the view (they use `fixed`/`min-h-dvh`, which the preview cannot have).
 */
const PublicCampaignPage = () => {
  const { t } = useTranslation();
  const { slug } = useParams<{ slug: string }>();
  const [searchParams] = useSearchParams();
  const refToken = searchParams.get('ref');

  // Campaign state
  const [campaign, setCampaign] = useState<CampaignInfo | null>(null);
  const [prizes, setPrizes] = useState<PrizeInfo[]>([]);
  const [entryMethods, setEntryMethods] = useState<EntryMethodData[]>([]);
  const [leaderboard, setLeaderboard] = useState<LeaderboardEntry[]>([]);
  const [winners, setWinners] = useState<PublicWinner[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  // Registration state
  const [registered, setRegistered] = useState(false);
  const [myToken, setMyToken] = useState<string | null>(null);
  /** Public referral code (`referralLink` of register): the only value that goes in `?ref=` */
  const [myReferralCode, setMyReferralCode] = useState<string | null>(null);
  const [myEntries, setMyEntries] = useState<ClientEntry[]>([]);
  const [completingId, setCompletingId] = useState<number | null>(null);
  const [serverTotal, setServerTotal] = useState<number | null>(null);
  // Feature 010: e-mail confirmation (50, rule 4b) and e-mail invites (51)
  /** `myParticipant.emailVerified`; null while unknown (no gate) */
  const [emailVerified, setEmailVerified] = useState<boolean | null>(null);
  /** False when the participant registered without e-mail (flag kept per slug, never the address) */
  const [participantHasEmail, setParticipantHasEmail] = useState(true);
  /** The address typed at sign-up in this session (memory only) */
  const [participantEmail, setParticipantEmail] = useState<string | null>(null);
  const [myInvites, setMyInvites] = useState<MyInviteInfo[]>([]);
  const location = useLocation();
  const navigate = useNavigate();
  const [liveMessage, setLiveMessage] = useState('');
  const successTitleRef = useRef<HTMLHeadingElement>(null);
  const focusSuccessRef = useRef(false);
  const joinSectionRef = useRef<HTMLElement>(null);
  // "Now" for the entry states: refreshed every minute so daily actions reopen at local midnight.
  const [now, setNow] = useState(() => Date.now());

  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), 60_000);
    return () => window.clearInterval(timer);
  }, []);

  /** Announces in the page's aria-live region (a repeated text is still announced). */
  const announce = useCallback((message: string) => {
    setLiveMessage((prev) => (prev === message ? `${message} ` : message));
  }, []);

  /**
   * Feature 010: `myParticipant.emailVerified` (rule 4b and the confirm-e-mail card) and, when the
   * campaign has an e-mail invite task, `myInvites`. Failures keep the previous state.
   */
  const loadParticipantState = useCallback((token: string, methods: readonly EntryMethodData[]) => {
    publicService.getMyParticipant(token)
      .then((info) => setEmailVerified(info ? info.emailVerified : null))
      .catch(() => { /* no gate when unknown: the server still applies the rule */ });
    if (methods.some((entry) => getEntryActionKind(entry.entryType) === 'emailInvite')) {
      publicService.getMyInvites(token).then(setMyInvites).catch(() => { /* keeps the list */ });
    }
  }, []);

  // Back from `/c/:slug/confirm-email` (router state): "E-mail confirmado. As tarefas foram liberadas."
  const unlockAnnounceRef = useRef(!!(location.state as CampaignReturnState | null)?.emailConfirmed);
  useEffect(() => {
    if (!unlockAnnounceRef.current) return;
    // Announced once: a reload does not repeat it.
    navigate(`${location.pathname}${location.search}`, { replace: true, state: null });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // Load campaign data on mount
  useEffect(() => {
    if (!slug) return;
    (async () => {
      try {
        setLoading(true);
        // One query: campaign + prizes + entry actions (both sorted by sortOrder).
        const details = await publicService.getCampaignDetails(slug);
        const campaignData = details ? details.campaign : null;
        setCampaign(campaignData);
        setPrizes(details ? details.prizes : []);
        // A link task without URL (legacy seed) is refused by the server: not offered (research R9).
        setEntryMethods(details ? details.entryMethods.filter(isEntryShownToParticipant) : []);

        // Load leaderboard
        try {
          const lb = await publicService.getLeaderboard(slug, 10);
          setLeaderboard(lb);
        } catch { /* leaderboard optional */ }

        // Feature 012: an ended campaign shows its winners in place of the ranking (when drawn).
        if (campaignData && isCampaignEnded(campaignData, Date.now())) {
          publicService.getWinners(slug).then(setWinners).catch(() => { /* the ranking stays */ });
        }

        if (campaignData) {
          // Track view
          publicService.trackView({
            campaignSlug: campaignData.slug ?? slug,
            referrer: document.referrer || null,
          }).catch(() => { /* non-critical */ });

          // Returning participant: reuse the token saved at registration
          const storedToken = loadParticipantToken(slug);
          if (storedToken) {
            setMyToken(storedToken);
            setMyReferralCode(loadParticipantReferralCode(slug));
            setParticipantHasEmail(loadParticipantHasEmail(slug));
            setRegistered(true);
            publicService.getMyEntries(storedToken).then(setMyEntries).catch(() => { /* ok */ });
            loadParticipantState(storedToken, details?.entryMethods ?? []);
          }
        }
      } catch (err) {
        setError(err instanceof Error ? err.message : t('public.errors.load_failed'));
      } finally {
        setLoading(false);
      }
    })();
    // The translation function only provides the fallback message; reloading on language change is not wanted.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [slug]);

  // The live region exists only after the loading: the announcement waits for it.
  useEffect(() => {
    if (loading || !unlockAnnounceRef.current) return undefined;
    const timer = window.setTimeout(() => {
      unlockAnnounceRef.current = false;
      announce(t('confirmEmail.unlockedAnnounce'));
    }, 300);
    return () => window.clearTimeout(timer);
  }, [loading, announce, t]);

  // Open Graph image = the cover, by its resolved URL (T045).
  useEffect(() => {
    if (!campaign) return;
    const cover = resolveImageSrc(campaign.topImageUrl, campaign.topImage);
    if (cover) setMetaProperty('og:image', cover);
  }, [campaign]);

  // Registration succeeded (the form already called publicService.register)
  const handleRegistered = useCallback(async (token: string, referralCode: string | null, email: string | null = null) => {
    const hasEmail = !!email;
    if (slug) {
      saveParticipantToken(slug, token, referralCode);
      saveParticipantHasEmail(slug, hasEmail);
    }
    focusSuccessRef.current = true;
    setMyToken(token);
    setMyReferralCode(referralCode);
    setParticipantEmail(email);
    setParticipantHasEmail(hasEmail);
    // A new participant has not confirmed the e-mail yet (the sign-up sent the link when required).
    setEmailVerified(false);
    setMyInvites([]);
    setRegistered(true);
    setServerTotal(0);
    setLiveMessage(t('public.success_title'));
    // Load participant entries
    try {
      const entries = await publicService.getMyEntries(token);
      setMyEntries(entries);
    } catch { /* ok */ }
  }, [slug, t]);

  /** Participant state again (EMAIL_ALREADY_CONFIRMED, EMAIL_NOT_CONFIRMED…): the server decides. */
  const reloadParticipant = useCallback(() => {
    if (!myToken) return;
    publicService.getMyEntries(myToken).then(setMyEntries).catch(() => { /* keeps the rows */ });
    loadParticipantState(myToken, entryMethods);
  }, [myToken, entryMethods, loadParticipantState]);

  /** `EMAIL_REQUIRED` came back: the participant has no e-mail (cards 4, 47, 50 and rule 4b). */
  const handleEmailRequired = useCallback(() => {
    setParticipantHasEmail(false);
    if (slug) saveParticipantHasEmail(slug, false);
  }, [slug]);

  /** `send-confirmation` (card 50 and the notice of §35.4). */
  const handleSendConfirmation = useCallback(async (): Promise<EmailSendOutcome> => {
    if (!myToken) return { ok: false, code: 'client_not_found' };
    try {
      const result = await publicService.sendConfirmation(myToken);
      if (result.sucesso) return { ok: true };
      if (result.code === 'EMAIL_ALREADY_CONFIRMED') reloadParticipant();
      if (result.code === 'EMAIL_REQUIRED') handleEmailRequired();
      return { ok: false, code: result.code ?? null, retryAfterSeconds: result.retryAfterSeconds ?? null };
    } catch (err) {
      if (err instanceof ApiError && err.status === 429) {
        return { ok: false, rateLimited: true, retryAfterSeconds: err.retryAfterSeconds };
      }
      return { ok: false, network: true };
    }
  }, [myToken, reloadParticipant, handleEmailRequired]);

  /** `invite-friends` (card 51): the rows and the list come again from the server. */
  const handleInviteFriends = useCallback(async (entryMethodId: number, emails: string[]): Promise<EmailInviteOutcome> => {
    if (!myToken) return { ok: false, code: 'client_not_found', results: [], entriesEarned: 0 };
    try {
      const result = await publicService.inviteFriends({ token: myToken, entryId: entryMethodId, emails });
      const results = (result.results ?? []).map((item) => ({ email: item.email, status: item.status }));
      const earned = result.entriesEarned ?? 0;
      if (typeof result.totalEntries === 'number') setServerTotal(result.totalEntries);
      if (result.code === 'EMAIL_NOT_CONFIRMED') setEmailVerified(false);
      // The form announces the summary itself ("2 convites enviados: +4 pontos.").
      publicService.getMyEntries(myToken).then(setMyEntries).catch(() => { /* keeps the rows */ });
      publicService.getMyInvites(myToken).then(setMyInvites).catch(() => { /* keeps the list */ });
      return { ok: result.sucesso, code: result.code ?? null, results, entriesEarned: earned };
    } catch (err) {
      if (err instanceof ApiError && err.status === 429) return { ok: false, rateLimited: true, results: [], entriesEarned: 0 };
      if (err instanceof ApiError && err.status === 400) return { ok: false, invalidRequest: true, results: [], entriesEarned: 0 };
      return { ok: false, network: true, results: [], entriesEarned: 0 };
    }
  }, [myToken]);

  // Focus goes to the success heading once the form is replaced (not when a stored token is restored)
  useEffect(() => {
    if (registered && focusSuccessRef.current) {
      focusSuccessRef.current = false;
      successTitleRef.current?.focus();
    }
  }, [registered]);

  // Handle entry completion (entryMethodId = CampaignEntry.entryId)
  // The card already opened the target URL in the click; this only credits the action. The answer
  // actions (question, code, wallet) pass `entryValue` and show their refusals inline (§27.2).
  const handleCompleteEntry = useCallback(async (
    entryMethodId: number,
    entryValue: string | null = null,
    extra?: EntryCompletionExtra,
  ): Promise<EntryCompletionOutcome> => {
    if (!myToken) return { ok: false, code: 'client_not_found' };
    // Forms (answers, consent, survey, loyalty) show their errors inline; plain buttons use toasts.
    const isAnswer = entryValue !== null || extra !== undefined;
    const reloadEntries = () => {
      publicService.getMyEntries(myToken).then(setMyEntries).catch(() => { /* keeps the local rows */ });
    };
    try {
      setCompletingId(entryMethodId);
      const result = await publicService.completeEntry({
        token: myToken,
        entryId: entryMethodId,
        entryValue,
        ...(extra?.consent !== undefined ? { consent: extra.consent } : {}),
        ...(extra?.surveyAnswers !== undefined ? { surveyAnswers: extra.surveyAnswers } : {}),
      });
      const outcome = toCompletionOutcome(result);
      if (!result.sucesso) {
        // Rule 4b (feature 010): the cards move to "Aguardando e-mail" (no toast).
        if (result.code === 'EMAIL_NOT_CONFIRMED') setEmailVerified(false);
        if (!isInlineRefusal(result.code)) {
          // The API message is not localized: the text always comes from the code.
          toast.error(t(`entryMethod.errors.${result.code ?? 'unknown'}`, {
            count: result.pointsMissing ?? 0,
            defaultValue: t('entryMethod.errors.unknown'),
          }));
          // The server state may differ from the local one (e.g. completed in another tab).
          reloadEntries();
        }
        return outcome;
      }
      const earned = result.entriesEarned ?? 0;
      if (typeof result.totalEntries === 'number') setServerTotal(result.totalEntries);
      setMyEntries((prev) => [...prev, toLocalClientEntry(entryMethodId, earned, result.completedAt ?? null, entryValue)]);
      if (typeof result.totalEntries === 'number') {
        announce(t('entryMethod.earned', { count: earned, total: result.totalEntries }));
      } else {
        announce(t('entryMethod.points', { count: earned }));
      }
      reloadEntries();
      return outcome;
    } catch (err) {
      // HTTP 429 (rate limit `entry`) has its own text; network/5xx keep the generic one.
      // The answer form shows it inline, the other cards a toast.
      if (err instanceof ApiError && err.status === 429) {
        if (!isAnswer) toast.error(t('entryMethod.errors.rateLimited'));
        return { ok: false, rateLimited: true };
      }
      if (!isAnswer) toast.error(t('entryMethod.errors.unknown'));
      return { ok: false, network: true };
    } finally {
      setCompletingId(null);
    }
  }, [myToken, t, announce]);

  /**
   * Upload (5) / purchase (16): sends the file. Success → local row "em análise" (no points, no
   * "+N"), polite announcement; SUBMISSION_PENDING → toast and reload (another tab sent one); the
   * file errors are shown by the form.
   */
  const handleSubmitFile = useCallback(async (
    entryMethodId: number,
    submission: EntrySubmissionInput,
  ): Promise<EntryCompletionOutcome> => {
    if (!myToken) return { ok: false, code: 'client_not_found' };
    const reloadEntries = () => {
      publicService.getMyEntries(myToken).then(setMyEntries).catch(() => { /* keeps the local rows */ });
    };
    try {
      const result = await publicService.submitEntry({
        token: myToken,
        entryId: entryMethodId,
        file: submission.file,
        orderNumber: submission.orderNumber ?? null,
      });
      if (!result.sucesso) {
        if (result.code === 'EMAIL_NOT_CONFIRMED') setEmailVerified(false);
        if (!isInlineRefusal(result.code)) {
          toast.error(t(`entryMethod.errors.${result.code ?? 'unknown'}`, {
            count: result.pointsMissing ?? 0,
            defaultValue: t('entryMethod.errors.unknown'),
          }));
          reloadEntries();
        }
        return toCompletionOutcome(result);
      }
      if (typeof result.totalEntries === 'number') setServerTotal(result.totalEntries);
      setMyEntries((prev) => [
        ...prev,
        toLocalClientEntry(entryMethodId, 0, result.completedAt ?? null, null, result.status ?? 2),
      ]);
      announce(t('entryMethod.upload.sentAnnounce'));
      reloadEntries();
      return { ok: true };
    } catch (err) {
      if (err instanceof ApiError && err.status === 429) return { ok: false, rateLimited: true };
      return { ok: false, network: true };
    }
  }, [myToken, t, announce]);

  // Visitor not registered: take them to the registration form with the hint.
  const handleJoinFirst = useCallback(() => {
    const section = joinSectionRef.current;
    section?.scrollIntoView?.({ behavior: 'smooth', block: 'start' });
    const firstField = section?.querySelector<HTMLElement>('input, select, textarea');
    firstField?.focus({ preventScroll: true });
    announce(t('entryMethod.joinFirst'));
  }, [announce, t]);

  const handleCopy = useCallback(async (link: string) => {
    try {
      await navigator.clipboard.writeText(link);
      toast.success(t('public.link_copied'), { description: t('public.link_copied_description') });
    } catch {
      toast.error(t('public.errors.copy_failed'));
    }
  }, [t]);

  // The server total also counts referral bonuses; before any completion, the sum of the entries is used.
  const entriesSum = myEntries.reduce((sum, entry) => sum + (entry.points || 0), 0);
  const totalPoints = serverTotal !== null ? Math.max(serverTotal, entriesSum) : entriesSum;

  // Loading state
  if (loading) {
    return (
      <main id="main" className="grid min-h-dvh place-items-center px-4">
        <Spinner size="lg" showLabel label={t('public.loading_campaign')} />
      </main>
    );
  }

  // Error state
  if (error && !campaign) {
    return (
      <main id="main">
        <PageContainer variant="public" className="py-10">
          <Alert variant="danger" title={t('public.errors.load_title')}>{error}</Alert>
        </PageContainer>
      </main>
    );
  }

  // Campaign not found
  if (!campaign) {
    return (
      <main id="main">
        <PageContainer variant="public" className="py-10">
          <Alert variant="warning" title={t('public.not_found')} />
        </PageContainer>
      </main>
    );
  }

  // contracts/referral.md: the link carries the public referral code, never the secret token.
  const referralLink = myReferralCode && campaign.slug
    ? buildReferralLink(window.location.origin, campaign.slug, myReferralCode)
    : null;
  // Public link of this page, without the query (it goes in the "Adicionar à agenda" event).
  const campaignUrl = `${window.location.origin}${window.location.pathname}`;

  // Entry states (data-model §6), in the campaign timezone; a visitor has no completions yet.
  const completions = registered ? myEntries : [];
  const campaignOpen = isCampaignOpen(campaign, now);
  // A mandatory "Confirmar e-mail" never blocks a participant without e-mail (feature 010).
  const pendingMandatory = hasPendingMandatory(entryMethods, completions, { participantHasEmail });
  // Rule 4b: campaign that requires a confirmed e-mail and a participant who has not confirmed it.
  const emailNotConfirmed = registered && !!campaign.requireEmailVerification && emailVerified === false;
  const entryStates = new Map(entryMethods.map((entry) => [
    entry.entryMethodId,
    getEntryMethodState({
      entry,
      completions,
      totalPoints: registered ? totalPoints : 0,
      hasPendingMandatory: pendingMandatory,
      campaignOpen,
      timezone: campaign.timezone,
      now,
      emailNotConfirmed,
    }),
  ]));
  // "N de M concluídas": approved tasks (a submission in review or rejected is not done yet).
  const completedCount = [...entryStates.values()].filter((result) => DONE_STATES.has(result.state)).length;
  // The participant's own row of the ranking ("(você)"): server rows carry the client id (local ones 0).
  const currentClientId = registered ? myEntries.find((row) => row.clientId > 0)?.clientId ?? null : null;

  // Logo = the brand logo (`logoImageUrl`, feature 015 R7); without it, the initial + brand name.
  const logoSrc = campaignLogoSrc(campaign);
  // Background image (§24): header and footer become solid strips so no text sits on it.
  const bgSrc = campaignBackgroundSrc(campaign);
  const hasBg = !!bgSrc;

  return (
    <div
      className="relative isolate flex min-h-dvh flex-col bg-background text-foreground"
      {...campaignThemeAttributes(campaign.themePrimaryColor, campaign.themeBgColor)}
    >
      <CampaignBackground imageUrl={bgSrc} mode={campaign.bgImageMode} overlay={campaign.bgOverlay} />
      <a
        href="#main"
        className="sr-only focus:not-sr-only focus:fixed focus:left-4 focus:top-4 focus:z-50 focus:rounded-md focus:bg-surface focus:px-4 focus:py-3 focus:font-semibold focus:shadow-lg"
      >
        {t('public.skip_to_content')}
      </a>

      {/* Public header (same column as the page); a full-width solid strip over a background image */}
      <header className={cn(hasBg && 'border-b border-border bg-surface shadow-sm')}>
        <div className="mx-auto flex h-16 w-full max-w-6xl items-center justify-between gap-4 px-4 sm:px-6">
          <div className="flex min-w-0 items-center gap-2">
            {logoSrc ? (
              <img src={logoSrc} alt="" className="h-9 w-auto max-w-32 object-contain" />
            ) : (
              <span
                aria-hidden="true"
                className="grid size-9 shrink-0 place-items-center rounded-full bg-accent font-display text-lg font-bold text-accent-foreground"
              >
                {campaign.title.charAt(0).toUpperCase()}
              </span>
            )}
            {/* Feature 014 (brands.md §10.1): "por {marca}" under the title. */}
            <span className="flex min-w-0 flex-col">
              <span className="truncate font-display text-lg font-bold">{campaign.title}</span>
              {campaign.brand?.name && (
                <span className="truncate text-xs text-muted-foreground">
                  {t('public.brand.by', { brand: campaign.brand.name })}
                </span>
              )}
            </span>
          </div>
          <LanguageSelect />
        </div>
      </header>

      {/* Up to 1152 px (feature 012, D1): the view decides one or two columns by its own width. */}
      <main id="main" tabIndex={-1} className="mx-auto w-full max-w-6xl flex-1 px-4 pb-10 pt-2 focus:outline-none sm:px-6">
        <p className="sr-only" aria-live="polite">{liveMessage}</p>

        <CampaignPageView
          mode="live"
          campaign={campaign}
          prizes={prizes}
          entryMethods={entryMethods}
          entryStates={entryStates}
          participant={{
            registered,
            totalPoints,
            completedCount,
            referralLink,
          }}
          leaderboard={leaderboard}
          winners={winners}
          currentClientId={currentClientId}
          pendingMandatory={pendingMandatory}
          campaignOpen={campaignOpen}
          completingId={completingId}
          refToken={refToken}
          joinSectionRef={joinSectionRef}
          successTitleRef={successTitleRef}
          completionValues={latestCompletionValues(completions)}
          campaignUrl={campaignUrl}
          onRegistered={handleRegistered}
          onCompleteEntry={handleCompleteEntry}
          onSubmitEntryFile={handleSubmitFile}
          completions={completions}
          onJoinFirst={handleJoinFirst}
          onCopyLink={handleCopy}
          participantEmail={participantEmail}
          participantHasEmail={participantHasEmail}
          emailVerified={registered ? emailVerified : null}
          invites={myInvites}
          onSendConfirmation={handleSendConfirmation}
          onEmailConfirmedElsewhere={reloadParticipant}
          onEmailRequired={handleEmailRequired}
          onInviteFriends={handleInviteFriends}
        />
      </main>

      {/* Feature 017: "Feito com Viralt" only on the plans that show it (`showViraltBadge`). */}
      {campaign.showViraltBadge === true && (
        <footer className={cn('border-t border-border', hasBg && 'bg-surface')}>
          <div className="mx-auto flex max-w-6xl items-center justify-center px-4 py-6 sm:px-6">
            <MadeWithBrand label={t('public.made_with')} tone={brandLogoToneFor(campaign.themeBgColor)} />
          </div>
        </footer>
      )}
    </div>
  );
};

export default PublicCampaignPage;
