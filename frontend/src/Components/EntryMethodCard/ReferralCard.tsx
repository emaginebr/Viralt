import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faCheck, faChevronDown, faCopy, faEnvelope, faFlagCheckered, faShareNodes, faUsers,
} from '@fortawesome/free-solid-svg-icons';
import { faWhatsapp } from '@fortawesome/free-brands-svg-icons';
import { Button, DropdownMenu, Input, cn } from '../ui';
import { buttonBase, BUTTON_TONES } from './cardStyles';

export interface ReferralCounterProps {
  count: number;
  /** `null` = no limit */
  limit: number | null;
}

/** "2 de 5 indicações" + progress bar (only with a limit), components.md §31.2. */
export const ReferralCounter = ({ count, limit }: ReferralCounterProps) => {
  const { t } = useTranslation();
  const hasLimit = limit !== null && limit > 0;
  const progress = hasLimit ? Math.min(100, Math.max(0, (count / (limit as number)) * 100)) : 0;
  return (
    <div className="flex flex-col gap-1.5">
      <p className="flex items-center gap-2 text-sm font-semibold text-foreground">
        <FontAwesomeIcon icon={faUsers} aria-hidden="true" />
        <span className="tabular-nums">
          {hasLimit
            ? t('entryMethod.referral.countLimit', { count, limit })
            : t('entryMethod.referral.count', { count })}
        </span>
      </p>
      {hasLimit && (
        <div aria-hidden="true" className="h-1.5 w-full overflow-hidden rounded-full bg-muted">
          <div className="h-full rounded-full bg-primary" style={{ width: `${progress}%` }} />
        </div>
      )}
    </div>
  );
};

export interface ReferralCardProps {
  /** `entryMethodId` (element ids) */
  id: number;
  points: number;
  /** The participant's `?ref=` link (public referral code, never the secret token) */
  referralLink: string;
  /** Referrals that earned points (rows of the referral task in `myEntries`) */
  count: number;
  limit: number | null;
  /** The limit was reached: points no longer added, the link still works */
  capped: boolean;
  /** Builder preview: inert (no clipboard, no share) */
  preview: boolean;
  /** Campaign title (share sheet title and e-mail subject) */
  campaignTitle: string;
  /** Text shared with the link (`public.share_message`) */
  shareText: string;
}

/**
 * Body of the "Indicar amigos" card (type 3) when the participant can share: link + Copiar,
 * Compartilhar (Web Share, or WhatsApp/E-mail menu) and the counter (components.md §31.2). There is
 * no "complete" button: the points come when a friend signs up through the link.
 */
const ReferralCard = ({
  id, points, referralLink, count, limit, capped, preview, campaignTitle, shareText,
}: ReferralCardProps) => {
  const { t } = useTranslation();
  const inputId = `em-${id}-ref-link`;
  const inputRef = useRef<HTMLInputElement>(null);
  const [copied, setCopied] = useState(false);
  const [notice, setNotice] = useState('');
  const timerRef = useRef<number | null>(null);

  useEffect(() => () => {
    if (timerRef.current !== null) window.clearTimeout(timerRef.current);
  }, []);

  /** Polite announcement (a repeated text is still announced). */
  const announce = (message: string) => setNotice((prev) => (prev === message ? `${message} ` : message));

  const copy = async () => {
    if (preview) return;
    try {
      if (!navigator.clipboard?.writeText) throw new Error('clipboard unavailable');
      await navigator.clipboard.writeText(referralLink);
      setCopied(true);
      if (timerRef.current !== null) window.clearTimeout(timerRef.current);
      timerRef.current = window.setTimeout(() => setCopied(false), 2000);
      announce(t('entryMethod.referral.copiedAnnounce'));
    } catch {
      inputRef.current?.select();
      announce(t('entryMethod.referral.copyFailed'));
    }
  };

  const canWebShare = !preview && typeof navigator !== 'undefined' && typeof navigator.share === 'function';

  const share = async () => {
    if (!canWebShare) return;
    try {
      await navigator.share({ title: campaignTitle, text: shareText, url: referralLink });
    } catch {
      /* AbortError (closed by the participant) is not an error; others fall back to Copiar */
    }
  };

  const whatsappUrl = `https://wa.me/?text=${encodeURIComponent(shareText)}`;
  const mailUrl = `mailto:?subject=${encodeURIComponent(campaignTitle)}&body=${encodeURIComponent(shareText)}`;

  const shareButton = (
    <button
      type="button"
      aria-haspopup={canWebShare ? undefined : 'menu'}
      onClick={canWebShare ? () => { void share(); } : undefined}
      className={cn(buttonBase, BUTTON_TONES.active)}
    >
      <FontAwesomeIcon icon={faShareNodes} aria-hidden="true" />
      <span>
        {t('entryMethod.referral.share')}
        <span className="sr-only">{': '}{t('entryMethod.referral.shareName')}</span>
      </span>
      {!canWebShare && <FontAwesomeIcon icon={faChevronDown} className="text-sm" aria-hidden="true" />}
    </button>
  );

  return (
    <div className="flex flex-col gap-3">
      {capped ? (
        <>
          <span className="inline-flex items-center gap-1.5 self-start whitespace-nowrap rounded-full bg-surface px-2.5 py-1 text-xs font-semibold text-success">
            <FontAwesomeIcon icon={faFlagCheckered} aria-hidden="true" />
            {t('entryMethod.referral.capped')}
          </span>
          <p className="text-sm text-foreground">{t('entryMethod.referral.cappedText')}</p>
        </>
      ) : (
        <p className="text-sm text-foreground">
          {t('entryMethod.referral.intro', { count: points })}
        </p>
      )}

      <div className="flex min-w-0 flex-col gap-2 @sm/page:flex-row @sm/page:items-end">
        <Input
          ref={inputRef}
          id={inputId}
          label={t('entryMethod.referral.linkLabel')}
          readOnly
          value={referralLink}
          className="font-mono text-sm"
          wrapperClassName="min-w-0 flex-1"
          onFocus={(event) => event.currentTarget.select()}
        />
        <Button
          variant="outline"
          className="min-h-12 shrink-0"
          // The name starts with the visible text (2.5.3); "Copiado" speaks for itself.
          aria-label={copied ? undefined : t('entryMethod.referral.copyName')}
          leftIcon={<FontAwesomeIcon icon={copied ? faCheck : faCopy} aria-hidden="true" />}
          onClick={() => { void copy(); }}
        >
          {copied ? t('entryMethod.referral.copied') : t('entryMethod.referral.copy')}
        </Button>
      </div>

      {!capped && (preview || canWebShare ? shareButton : (
        <DropdownMenu
          // Non-modal: the page around keeps no aria-hidden on focusable links (axe aria-hidden-focus).
          modal={false}
          align="start"
          className="w-(--radix-dropdown-menu-trigger-width)"
          trigger={shareButton}
          items={[
            {
              icon: <FontAwesomeIcon icon={faWhatsapp} className="size-5 text-muted-foreground" />,
              label: (
                <span>
                  {t('entryMethod.referral.shareWhatsapp')}
                  <span className="sr-only"> {t('shared.opensNewTab')}</span>
                </span>
              ),
              onSelect: () => { window.open(whatsappUrl, '_blank', 'noopener'); },
            },
            {
              icon: <FontAwesomeIcon icon={faEnvelope} className="size-5 text-muted-foreground" />,
              label: t('entryMethod.referral.shareEmail'),
              onSelect: () => { window.location.href = mailUrl; },
            },
          ]}
        />
      ))}

      <ReferralCounter count={count} limit={limit} />
      <p className="sr-only" aria-live="polite">{notice}</p>
    </div>
  );
};

export default ReferralCard;
