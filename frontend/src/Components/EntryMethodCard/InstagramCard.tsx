import { useEffect, useRef, useState, type ReactNode, type Ref } from 'react';
import { useTranslation } from 'react-i18next';
import type { TFunction } from 'i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faArrowUpRightFromSquare, faCheck } from '@fortawesome/free-solid-svg-icons';
import { faCopy } from '@fortawesome/free-regular-svg-icons';
import { faInstagram } from '@fortawesome/free-brands-svg-icons';
import { Spinner, cn } from '../ui';
import { ENTRY_ACTION_TYPE, INSTAGRAM_PROFILE_TYPES, getEntryAction } from '../../Services/entryActionCatalog';
import { instagramHandleLabel, normalizeHashtags } from '../../Services/instagram';
import type { EntryMethodData } from '../../types/campaignEntry';
import { BUTTON_TONES, buttonBase } from './cardStyles';

/** Outline look of the card buttons (48 px, full width), components.md §37.3–§37.4. */
export const OUTLINE_BUTTON = cn(
  buttonBase,
  'border border-input bg-surface text-foreground hover:bg-surface-2 cursor-pointer motion-safe:active:translate-y-px',
);

/** `@marca` of the task target (profile tasks, and the mention of 57), or null. */
export const instagramTargetHandle = (entry: Pick<EntryMethodData, 'entryType' | 'url'>): string | null =>
  INSTAGRAM_PROFILE_TYPES.has(entry.entryType) ? instagramHandleLabel(entry.url) : null;

/** Minimum of friends of the tag-friends task (55): the saved value, 2 by default. */
const minMentionsOf = (entry: Pick<EntryMethodData, 'minMentions'>): number =>
  typeof entry.minMentions === 'number' && entry.minMentions > 0 ? entry.minMentions : 2;

/**
 * Text of the action ("Seguir @marca", "Comentar marcando 2 amigos"…), components.md §39.1. Used in
 * the "O que fazer" block (without the bold) and as the CTA of the blocked / not-joined states.
 */
export const instagramActionText = (t: TFunction, entry: EntryMethodData): string => {
  const action = getEntryAction(entry.entryType);
  const key = action?.key ?? 'instagramFollow';
  const handle = instagramTargetHandle(entry) ?? t('instagram.profilePlaceholder');
  const hashtags = normalizeHashtags(entry.entryLabel);
  switch (entry.entryType) {
    case ENTRY_ACTION_TYPE.INSTAGRAM_TAG_FRIENDS:
      return t(`entryActions.${key}.cta`, { count: minMentionsOf(entry) });
    case ENTRY_ACTION_TYPE.INSTAGRAM_PUBLISH_POST:
      if (!hashtags && instagramTargetHandle(entry)) return t(`entryActions.${key}.ctaMention`, { handle });
      return t(`entryActions.${key}.cta`, { hashtags: hashtags || '#' });
    default:
      return t(`entryActions.${key}.cta`, { handle });
  }
};

/**
 * The action text with the target in bold (`Seguir **@marca**`), by splitting the translated text on
 * a marker: the translation keeps the word order of each language.
 */
const BOLD = '\u0000';
const withBold = (text: string, value: string, mono = false, id?: string): ReactNode => {
  const parts = text.split(BOLD);
  const bold = <b id={id} className={cn('break-all font-semibold', mono && 'font-mono')}>{value}</b>;
  if (parts.length !== 2) {
    // Translation without the marker: the value still shows (and can be selected by "Copiar").
    return id ? <>{text} {bold}</> : text;
  }
  return (
    <>
      {parts[0]}
      {bold}
      {parts[1]}
    </>
  );
};

/** "Copiar" of the keyword / hashtags (components.md §37.1): "Copiado" for 2 s, polite announcement. */
const CopyButton = ({ value, name, preview, sourceId }: { value: string; name: string; preview: boolean; sourceId: string }) => {
  const { t } = useTranslation();
  const [copied, setCopied] = useState(false);
  const [notice, setNotice] = useState('');
  const timerRef = useRef<number | null>(null);

  useEffect(() => () => {
    if (timerRef.current !== null) window.clearTimeout(timerRef.current);
  }, []);

  const announce = (message: string) => setNotice((prev) => (prev === message ? `${message} ` : message));

  const copy = async () => {
    if (preview) return;
    try {
      if (!navigator.clipboard?.writeText) throw new Error('clipboard unavailable');
      await navigator.clipboard.writeText(value);
      setCopied(true);
      if (timerRef.current !== null) window.clearTimeout(timerRef.current);
      timerRef.current = window.setTimeout(() => setCopied(false), 2000);
      announce(t('instagram.copiedAnnounce'));
    } catch {
      // Falls back to selecting the text, so the participant can copy it by hand.
      const node = document.getElementById(sourceId);
      const selection = window.getSelection?.();
      if (node && selection && typeof document.createRange === 'function') {
        const range = document.createRange();
        range.selectNodeContents(node);
        selection.removeAllRanges();
        selection.addRange(range);
      }
      announce(t('instagram.copyFailed'));
    }
  };

  return (
    <>
      <button
        type="button"
        onClick={() => { void copy(); }}
        className={cn(
          'inline-flex min-h-11 shrink-0 cursor-pointer items-center gap-2 rounded-md border border-input bg-surface px-3',
          'text-sm font-semibold text-foreground transition-colors duration-150 hover:bg-surface-2',
          'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring',
        )}
      >
        <FontAwesomeIcon icon={copied ? faCheck : faCopy} aria-hidden="true" />
        <span>{copied ? t('instagram.copied') : t('instagram.copy')}</span>
        {!copied && <span className="sr-only"> {name}</span>}
      </button>
      <span className="sr-only" aria-live="polite">{notice}</span>
    </>
  );
};

export interface InstagramAskProps {
  entry: EntryMethodData;
  /** `{base}-ask`: goes in the `aria-describedby` of the buttons */
  id: string;
  preview: boolean;
}

/**
 * "O que fazer" block (components.md §37.1): the action with the target in bold, the keyword (54) or
 * the hashtags (57) with "Copiar", the instructions and the mention of 57.
 */
export const InstagramAsk = ({ entry, id, preview }: InstagramAskProps) => {
  const { t } = useTranslation();
  const key = getEntryAction(entry.entryType)?.key ?? 'instagramFollow';
  const handle = instagramTargetHandle(entry);
  const keyword = entry.entryType === ENTRY_ACTION_TYPE.INSTAGRAM_COMMENT ? (entry.entryLabel ?? '').trim() : '';
  const isPublish = entry.entryType === ENTRY_ACTION_TYPE.INSTAGRAM_PUBLISH_POST;
  const hashtags = isPublish ? normalizeHashtags(entry.entryLabel) : '';
  const instructions = isPublish ? (entry.instructions ?? '').trim() : '';

  const main = (() => {
    switch (entry.entryType) {
      case ENTRY_ACTION_TYPE.INSTAGRAM_FOLLOW:
      case ENTRY_ACTION_TYPE.INSTAGRAM_VISIT_PROFILE: {
        const shown = handle ?? t('instagram.profilePlaceholder');
        return withBold(t(`entryActions.${key}.cta`, { handle: BOLD }), shown);
      }
      case ENTRY_ACTION_TYPE.INSTAGRAM_TAG_FRIENDS: {
        const count = minMentionsOf(entry);
        return withBold(t('instagram.tagFriendsAsk', { friends: BOLD }), t('instagram.friends', { count }));
      }
      case ENTRY_ACTION_TYPE.INSTAGRAM_PUBLISH_POST:
        if (!hashtags) {
          return withBold(t(`entryActions.${key}.ctaMention`, { handle: BOLD }), handle ?? t('instagram.profilePlaceholder'));
        }
        return null;
      default:
        return instagramActionText(t, entry);
    }
  })();

  return (
    <div id={id} className="flex flex-col gap-1.5 rounded-md bg-surface-2 px-3 py-2.5">
      <p className="text-xs font-semibold uppercase tracking-wide text-muted-foreground">{t('instagram.ask')}</p>
      {instructions && <p className="whitespace-pre-line break-words text-sm text-foreground">{instructions}</p>}
      {main && <p className="break-words text-base text-foreground">{main}</p>}
      {keyword && (
        <div className="flex flex-wrap items-center justify-between gap-2">
          <p className="min-w-0 break-words text-sm text-foreground">
            {withBold(t('instagram.keyword', { keyword: BOLD }), keyword, true, `${id}-keyword`)}
          </p>
          <CopyButton
            value={keyword}
            name={t('instagram.copyKeyword', { keyword })}
            preview={preview}
            sourceId={`${id}-keyword`}
          />
        </div>
      )}
      {hashtags && (
        <div className="flex flex-wrap items-center justify-between gap-2">
          <p className="min-w-0 break-words text-base text-foreground">
            {withBold(t(`entryActions.${key}.cta`, { hashtags: BOLD }), hashtags, true, `${id}-hashtags`)}
          </p>
          <CopyButton value={hashtags} name={t('instagram.copyHashtags')} preview={preview} sourceId={`${id}-hashtags`} />
        </div>
      )}
      {hashtags && handle && (
        <p className="break-words text-sm text-foreground">{withBold(t('instagram.mention', { handle: BOLD }), handle)}</p>
      )}
    </div>
  );
};

/** Instagram home: where the participant publishes the post of the publish-post task (57). */
export const INSTAGRAM_HOME_URL = 'https://www.instagram.com/';

export interface InstagramOpenLinkProps {
  entry: EntryMethodData;
  /** `accent` before the first click; `outline` otherwise */
  emphasis: 'accent' | 'outline';
  preview: boolean;
  describedBy?: string;
  onOpen?: () => void;
}

/**
 * "Abrir no Instagram" (FR-013, components.md §37.1): a link with the button look, new tab,
 * `rel="noopener noreferrer"`, announced as "(abre em nova aba)". The profile/post tasks open their
 * target (no `href` without a valid one, e.g. the preview of an empty field); the publish-post task
 * (57) opens Instagram itself, where the participant publishes.
 */
export const InstagramOpenLink = ({ entry, emphasis, preview, describedBy, onOpen }: InstagramOpenLinkProps) => {
  const { t } = useTranslation();
  const isPublish = entry.entryType === ENTRY_ACTION_TYPE.INSTAGRAM_PUBLISH_POST;
  const handle = instagramTargetHandle(entry);
  const target = isPublish
    ? t('instagram.openTargetHome')
    : handle
      ? t('instagram.openTargetProfile', { handle })
      : t('instagram.openTargetPost');
  const href = isPublish ? INSTAGRAM_HOME_URL : entry.url?.trim() || undefined;
  return (
    <a
      href={preview ? undefined : href}
      target="_blank"
      rel="noopener noreferrer"
      aria-describedby={describedBy}
      onClick={() => onOpen?.()}
      className={emphasis === 'accent' ? cn(buttonBase, BUTTON_TONES.active) : OUTLINE_BUTTON}
    >
      <FontAwesomeIcon icon={faInstagram} aria-hidden="true" />
      <span>
        {t('instagram.open')}
        <span className="sr-only">: {target}</span>
      </span>
      <FontAwesomeIcon icon={faArrowUpRightFromSquare} className="text-sm" aria-hidden="true" />
    </a>
  );
};

export interface InstagramTrustBodyProps {
  entry: EntryMethodData;
  askId: string;
  preview: boolean;
  /** `complete-entry` running (the page's `completingId`) */
  loading: boolean;
  onDone: () => void;
  /** Ref of "Já fiz" (the card moves the focus to its state button after the success) */
  doneRef?: Ref<HTMLButtonElement>;
}

/**
 * Body of every Instagram task (components.md §37.3): 1. "Abrir no Instagram"; 2. "Já fiz"
 * (complete-entry, points right away). Both always active; the emphasis moves to "Já fiz" after
 * "Abrir" is clicked. On 57 the "O que fazer" block above shows what to publish (hashtags/mention).
 */
export const InstagramTrustBody = ({ entry, askId, preview, loading, onDone, doneRef }: InstagramTrustBodyProps) => {
  const { t } = useTranslation();
  const [opened, setOpened] = useState(false);
  const key = getEntryAction(entry.entryType)?.key ?? 'instagramFollow';
  const trustId = `em-${entry.entryMethodId}-trust`;
  const step1 = t(`instagram.trust.step1.${key}`, { count: minMentionsOf(entry) });

  const step = (n: number, text: string) => (
    <p className="flex items-center gap-2 text-sm font-semibold text-foreground">
      <span
        aria-hidden="true"
        className="grid size-6 shrink-0 place-items-center rounded-full bg-secondary text-xs text-secondary-foreground tabular-nums"
      >
        {n}
      </span>
      {text}
    </p>
  );

  return (
    <>
      <ol className="flex flex-col gap-3">
        <li className="flex flex-col gap-1.5">
          {step(1, step1)}
          <InstagramOpenLink
            entry={entry}
            emphasis={opened ? 'outline' : 'accent'}
            preview={preview}
            onOpen={() => setOpened(true)}
          />
        </li>
        <li className="flex flex-col gap-1.5">
          {step(2, t('instagram.trust.step2'))}
          <button
            ref={doneRef}
            type="button"
            aria-describedby={`${askId} ${trustId}`}
            aria-busy={loading || undefined}
            aria-disabled={loading || undefined}
            onClick={() => { if (!preview && !loading) onDone(); }}
            className={cn(opened ? cn(buttonBase, BUTTON_TONES.active) : OUTLINE_BUTTON, loading && 'cursor-progress')}
          >
            {loading ? <Spinner size="sm" decorative /> : <FontAwesomeIcon icon={faCheck} aria-hidden="true" />}
            <span>
              {loading ? t('instagram.trust.registering') : t('instagram.trust.done')}
              {!loading && (
                <span className="sr-only">
                  {': '}
                  {t('entryMethod.state.actionDetails', { title: entry.title, count: entry.points })}
                </span>
              )}
            </span>
          </button>
        </li>
      </ol>
      <p id={trustId} className="text-sm text-muted-foreground">{t('instagram.trust.hint')}</p>
    </>
  );
};
