import { useEffect, useCallback, useRef, useState } from 'react';
import { useParams, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faArrowUpRightFromSquare, faCopy, faHourglassHalf } from '@fortawesome/free-solid-svg-icons';
import { publicService, type ClientEntry } from '../../Services/publicService';
import {
  buildReferralLink, loadParticipantReferralCode, loadParticipantToken, saveParticipantToken,
} from '../../Services/apiHelpers';
import type { CampaignInfo } from '../../types/campaign';
import { campaignLogoSrc, resolveImageSrc } from '../../Services/imageUrl';
import CampaignBackground, { campaignBackgroundSrc } from '../../Components/CampaignBackground';
import CountdownTimer from '../../Components/CountdownTimer';
import CampaignJoinForm from '../../Components/CampaignJoinForm';
import { CampaignStatusBadge } from '../../Components/CampaignStatusBadge';
import LanguageSelect from '../../Components/LanguageSelect';
import { brandLogoToneFor, campaignThemeAttributes } from '../../Components/campaignTheme';
import { MadeWithBrand } from '../../Components/BrandLogo';
import BrandPublicCard from '../../Components/CampaignPageView/BrandPublicCard';
import { Alert, Button, Spinner, buttonClasses, cn, richContentClasses } from '../../Components/ui';

const WidgetPage = () => {
  const { t } = useTranslation();
  const { slug } = useParams<{ slug: string }>();
  const [searchParams] = useSearchParams();
  const refToken = searchParams.get('ref');
  // Anonymous visitors: the campaign comes from the public GraphQL query, not the admin context.
  const [selectedCampaign, setSelectedCampaign] = useState<CampaignInfo | null>(null);

  const rootRef = useRef<HTMLDivElement>(null);
  const [myToken, setMyToken] = useState<string | null>(null);
  /** Public referral code (`referralLink` of register): the only value that goes in `?ref=` */
  const [myReferralCode, setMyReferralCode] = useState<string | null>(null);
  const [myEntries, setMyEntries] = useState<ClientEntry[]>([]);
  const focusSuccessRef = useRef(false);

  // Load campaign by slug on mount
  useEffect(() => {
    if (!slug) return;
    let cancelled = false;
    const loadCampaign = async () => {
      try {
        const result = await publicService.getCampaign(slug);
        if (!cancelled && result) {
          setSelectedCampaign(result);
          // Returning participant: reuse the token saved at registration
          const storedToken = loadParticipantToken(slug);
          if (storedToken) {
            setMyToken(storedToken);
            setMyReferralCode(loadParticipantReferralCode(slug));
            publicService.getMyEntries(storedToken)
              .then((entries) => { if (!cancelled) setMyEntries(entries); })
              .catch(() => { /* ok */ });
          }
        }
      } catch {
        /* silent fail for widget */
      }
    };
    loadCampaign();
    return () => { cancelled = true; };
  }, [slug]);

  // Send the content height to the parent (contracts/widget-embed.md). The root element is
  // measured, not documentElement.scrollHeight, so the iframe can also shrink.
  useEffect(() => {
    const root = rootRef.current;
    if (!slug || !root) return undefined;

    const sendHeight = (): void => {
      const height = Math.ceil(root.getBoundingClientRect().height);
      window.parent.postMessage({ type: 'viralt-resize', slug, height }, '*');
    };

    sendHeight();
    window.addEventListener('resize', sendHeight);
    const observer = new ResizeObserver(sendHeight);
    observer.observe(root);

    return () => {
      window.removeEventListener('resize', sendHeight);
      observer.disconnect();
    };
  }, [slug]);

  // Set Open Graph meta tags
  useEffect(() => {
    if (!selectedCampaign) return;
    document.title = selectedCampaign.title;

    const setMeta = (property: string, content: string) => {
      let tag = document.querySelector(`meta[property="${property}"]`) as HTMLMetaElement | null;
      if (!tag) {
        tag = document.createElement('meta');
        tag.setAttribute('property', property);
        document.head.appendChild(tag);
      }
      tag.setAttribute('content', content);
    };

    setMeta('og:title', selectedCampaign.title);
    if (selectedCampaign.description) setMeta('og:description', selectedCampaign.description.replace(/<[^>]*>/g, ''));
    const coverUrl = resolveImageSrc(selectedCampaign.topImageUrl, selectedCampaign.topImage);
    if (coverUrl) setMeta('og:image', coverUrl);
    if (selectedCampaign.slug) setMeta('og:url', `${window.location.origin}/c/${selectedCampaign.slug}`);
    setMeta('og:type', 'website');
  }, [selectedCampaign]);

  const handleRegistered = useCallback(async (token: string, referralCode: string | null) => {
    if (slug) saveParticipantToken(slug, token, referralCode);
    focusSuccessRef.current = true;
    setMyToken(token);
    setMyReferralCode(referralCode);
    try {
      const entries = await publicService.getMyEntries(token);
      setMyEntries(entries);
    } catch { /* ok */ }
  }, [slug]);

  // The form is replaced by the success state: move focus there instead of losing it to <body>
  // (not when a stored token is restored on load).
  useEffect(() => {
    if (myToken && focusSuccessRef.current) {
      focusSuccessRef.current = false;
      document.getElementById('w-success')?.focus();
    }
  }, [myToken]);

  const handleCopy = useCallback(async (link: string) => {
    try {
      await navigator.clipboard.writeText(link);
      toast.success(t('public.link_copied'), { description: t('public.link_copied_description') });
    } catch {
      toast.error(t('public.errors.copy_failed'));
    }
  }, [t]);

  const campaign = selectedCampaign;
  const campaignSlug = campaign?.slug ?? slug;
  const fullPageUrl = campaignSlug ? `${window.location.origin}/c/${campaignSlug}` : null;
  // contracts/referral.md: the link carries the public referral code, never the secret token.
  const referralLink = myReferralCode && campaignSlug
    ? buildReferralLink(window.location.origin, campaignSlug, myReferralCode)
    : null;
  const totalPoints = myEntries.reduce((sum, entry) => sum + (entry.points || 0), 0);
  // Images by their resolved URLs (`*Url`); legacy links still work, bare keys never are a src.
  // Logo = the brand logo only (feature 015, R7).
  const logoSrc = campaignLogoSrc(campaign);
  const coverSrc = campaign ? resolveImageSrc(campaign.topImageUrl, campaign.topImage) : null;
  const bgSrc = campaign ? campaignBackgroundSrc(campaign) : null;

  return (
    // Root measured by the ResizeObserver: no viewport-based height here (contract).
    // The organizer background (when applied) and the neutral set go on this root (contracts/frontend-ui.md).
    <div
      ref={rootRef}
      className="relative isolate bg-background p-3 text-foreground sm:p-4"
      {...(campaign ? campaignThemeAttributes(campaign.themePrimaryColor, campaign.themeBgColor) : {})}
    >
      {/* Background around the widget card (§24.2); "Fixa ao rolar" renders as "Cobrir" in the iframe. */}
      {campaign && (
        <CampaignBackground imageUrl={bgSrc} mode={campaign.bgImageMode} overlay={campaign.bgOverlay} allowFixed={false} />
      )}
      {!campaign ? (
        <div className="flex justify-center p-4">
          <Spinner size="sm" label={t('loading')} />
        </div>
      ) : (
        <main className="mx-auto w-full max-w-md overflow-hidden rounded-xl border border-border bg-surface text-surface-foreground">
          <div className="h-1 bg-brand-gradient" aria-hidden="true" />
          {/* Compact header */}
          <div className="px-4 pb-4 pt-4">
            <div className="flex items-center gap-2">
              {logoSrc ? (
                <img src={logoSrc} alt="" className="h-8 w-auto max-w-24 rounded-sm object-contain" />
              ) : (
                <span
                  aria-hidden="true"
                  className="grid size-9 place-items-center rounded-full bg-accent font-display text-lg font-bold text-accent-foreground"
                >
                  {campaign.title.charAt(0).toUpperCase()}
                </span>
              )}
              <span className="ml-auto">
                <CampaignStatusBadge status={campaign.status} hideUnknown />
              </span>
            </div>
            <h1 className="mt-3 font-display text-2xl font-bold">{campaign.title}</h1>
            {campaign.endTime && (
              <p className="mt-2 flex items-center gap-2 text-sm text-muted-foreground">
                <FontAwesomeIcon icon={faHourglassHalf} aria-hidden="true" />
                <span>
                  {t('public.ends_in')}{' '}
                  <span className="font-display text-base text-foreground tabular-nums">
                    <CountdownTimer endDate={campaign.endTime} variant="inline" />
                  </span>
                </span>
              </p>
            )}
          </div>

          {coverSrc && <img src={coverSrc} alt="" className="block h-auto w-full" />}

          {campaign.description && (
            <div
              className={cn('border-y border-border px-4 py-3 text-sm', richContentClasses)}
              dangerouslySetInnerHTML={{ __html: campaign.description }}
            />
          )}

          {!myToken ? (
            <section aria-labelledby="w-join" className="flex flex-col gap-4 p-4">
              <h2 id="w-join" className="font-sans text-base font-bold">{t('widget.join_title')}</h2>
              <CampaignJoinForm
                campaign={campaign}
                refToken={refToken}
                onRegistered={handleRegistered}
                idPrefix="w"
                labelledBy="w-join"
                compact
              />
              {campaign.totalParticipants > 0 && (
                <p className="text-center text-sm text-muted-foreground">
                  <b className="text-foreground tabular-nums">{campaign.totalParticipants.toLocaleString()}</b>{' '}
                  {t('public.participants_suffix')}
                </p>
              )}
            </section>
          ) : (
            <section aria-label={t('public.success_title')} className="flex flex-col gap-4 p-4">
              <Alert
                id="w-success"
                tabIndex={-1}
                variant="success"
                title={t('public.success_title')}
                className="focus:outline-none"
              >
                {t('widget.success_points', { count: totalPoints })}
              </Alert>
              {referralLink && (
                <Button
                  variant="accent"
                  fullWidth
                  leftIcon={<FontAwesomeIcon icon={faCopy} aria-hidden="true" />}
                  onClick={() => handleCopy(referralLink)}
                >
                  {t('widget.copy_referral')}
                </Button>
              )}
              {fullPageUrl && (
                <a
                  href={fullPageUrl}
                  target="_blank"
                  rel="noopener noreferrer"
                  className={buttonClasses({ variant: 'outline', fullWidth: true })}
                >
                  {t('widget.open_full_page')}
                  <FontAwesomeIcon icon={faArrowUpRightFromSquare} aria-hidden="true" className="text-xs" />
                  <span className="sr-only"> {t('shared.opensNewTab')}</span>
                </a>
              )}
            </section>
          )}

          {/* Feature 014 (brands.md §10.3): who promotes, before the footer. */}
          <BrandPublicCard brand={campaign.brand} variant="widget" />

          {/* Widget footer */}
          <footer className="flex flex-wrap items-center justify-between gap-2 border-t border-border bg-surface-2 px-4 py-1 text-xs text-muted-foreground">
            <LanguageSelect variant="footer" />
            {/* Inside the card (surface), so the logo follows the card's set, not the outer background.
                Feature 017: only on the plans that show it (`showViraltBadge`). */}
            {campaign.showViraltBadge === true && (
              <MadeWithBrand label={t('public.made_with')} tone={brandLogoToneFor(campaign.themeBgColor)} className="px-1" />
            )}
          </footer>
        </main>
      )}
    </div>
  );
};

export default WidgetPage;
