import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faArrowUpRightFromSquare, faCheck, faCircleCheck, faCircleExclamation, faHashtag, faLink, type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { faInstagram } from '@fortawesome/free-brands-svg-icons';
import { Input, Textarea, cn, describedBy, textLinkClasses } from '../../../Components/ui';
import { ENTRY_ACTION_TYPE, INSTAGRAM_POST_TYPES, isBrandProfileForced } from '../../../Services/entryActionCatalog';
import {
  INSTAGRAM_LABEL_MAX_LENGTH, INSTAGRAM_MIN_MENTIONS_DEFAULT, INSTAGRAM_MIN_MENTIONS_MAX, INSTAGRAM_MIN_MENTIONS_MIN,
  formatHashtagsInput, instagramDisplayUrl, instagramProfileUrl, normalizeInstagramHandle, normalizeInstagramPost,
} from '../../../Services/instagram';
import { ENTRY_INSTRUCTIONS_MAX_LENGTH, type EntryMethodField } from '../../../Services/entryMethodValidation';
import type { EntryMethodFormItem } from '../../../types/campaignEntry';
import { brandProfileUrl, type EntryBrandState } from '../../../Services/brandTarget';
import { BRAND_NETWORK_INSTAGRAM } from '../../../Services/brandNetworkCatalog';
import BrandTargetField, { BrandMissingAlert, contentLinkHint, entryNetworkName } from './BrandTargetField';

export interface InstagramFieldsProps {
  item: EntryMethodFormItem;
  fieldId: (field: EntryMethodField) => string;
  errorText: (field: EntryMethodField) => string | undefined;
  update: (patch: Partial<EntryMethodFormItem>) => void;
  markTouched: (field: EntryMethodField) => void;
  announce?: (message: string) => void;
  /**
   * Feature 014 (brands.md §9.3): with the brand, follow (2) and visit profile (52) always use the
   * brand profile and the posts (53–56) must be of the brand Instagram.
   */
  brand?: EntryBrandState;
}

const P = 'campaignBuilder.entries.fields';

const MIN_MENTIONS_OPTIONS = Array.from(
  { length: INSTAGRAM_MIN_MENTIONS_MAX - INSTAGRAM_MIN_MENTIONS_MIN + 1 },
  (_, index) => INSTAGRAM_MIN_MENTIONS_MIN + index,
);

/** Fixed line of the builder (dashed box, entry-methods.md §12.4 and §12.5). */
export const FixedLine = ({ id, icon, title, text }: { id?: string; icon: IconDefinition; title: string; text: string }) => (
  <div id={id} className="flex items-start gap-3 rounded-md border border-dashed border-border bg-surface-2 p-3 text-sm">
    <FontAwesomeIcon icon={icon} className="mt-0.5 text-muted-foreground" aria-hidden="true" />
    <span className="flex min-w-0 flex-col gap-0.5">
      <span className="font-semibold text-foreground">{title}</span>
      <span className="text-muted-foreground">{text}</span>
    </span>
  </div>
);

/** "Abrir perfil" / "Abrir publicação": new tab, announced (§12.6, §12.9). */
const OpenLink = ({ href, children }: { href: string; children: ReactNode }) => {
  const { t } = useTranslation();
  return (
    <a href={href} target="_blank" rel="noopener noreferrer" className={cn(textLinkClasses, 'inline-flex min-h-11 items-center gap-1.5')}>
      {children}
      <FontAwesomeIcon icon={faArrowUpRightFromSquare} className="text-xs" aria-hidden="true" />
      <span className="sr-only"> {t(`${P}.opensNewTab`)}</span>
    </a>
  );
};

/** Line under a valid profile/post: what was recognized and the link to check it (§12.6). */
const Recognized = ({ id, text, href, linkLabel }: { id: string; text: ReactNode; href: string; linkLabel: string }) => (
  <p id={id} className="-mt-3 flex flex-wrap items-center gap-x-3 text-sm text-foreground">
    <span className="inline-flex min-w-0 items-center gap-1.5">
      <FontAwesomeIcon icon={faCircleCheck} className="text-success" aria-hidden="true" />
      <span className="min-w-0 break-all">{text}</span>
    </span>
    <OpenLink href={href}>{linkLabel}</OpenLink>
  </p>
);

/**
 * Own fields of the 7 Instagram actions in the "Métodos de pontuar" step (docs/design/
 * entry-methods.md §12.2–§12.6): profile or post (normalized on blur, with the recognized line), the
 * keyword (54), the minimum of friends as 1–5 pills (55) and hashtags + mention + instructions (57).
 */
const InstagramFields = ({ item, fieldId, errorText, update, markTouched, announce, brand }: InstagramFieldsProps) => {
  const { t } = useTranslation();
  const type = item.entryType;
  // Feature 014: the brand rules of the post (hint + missing profile).
  const postBrandHint = brand && INSTAGRAM_POST_TYPES.has(type) ? contentLinkHint(t, item, brand) : null;
  const postProfileMissing = !!brand?.brand && INSTAGRAM_POST_TYPES.has(type)
    && !brandProfileUrl(brand.brand, BRAND_NETWORK_INSTAGRAM);
  const isPublish = type === ENTRY_ACTION_TYPE.INSTAGRAM_PUBLISH_POST;
  const isPost = INSTAGRAM_POST_TYPES.has(type);
  const urlId = fieldId('targetUrl');
  const labelId = fieldId('entryLabel');
  const base = urlId.replace(/-url$/, '');
  const urlError = errorText('targetUrl');
  const labelError = errorText('entryLabel');

  // --- Profile (2, 52; mention of 57) ---
  const profileHandle = !isPost ? normalizeInstagramHandle(item.targetUrl) : null;
  const profileField = () => {
    const recognizedId = `${base}-ig-ok`;
    return (
      <>
        <Input
          id={urlId}
          type="text"
          autoComplete="off"
          autoCapitalize="none"
          spellCheck={false}
          required={!isPublish}
          label={t(isPublish ? `${P}.igMention` : `${P}.igProfile`)}
          hint={t(isPublish ? `${P}.igMentionHint` : `${P}.igProfileHint`)}
          placeholder={t(`${P}.igProfilePlaceholder`)}
          leftAddon={<FontAwesomeIcon icon={faInstagram} aria-hidden="true" />}
          value={item.targetUrl}
          error={urlError}
          aria-describedby={profileHandle && !urlError ? recognizedId : undefined}
          onChange={(event) => update({ targetUrl: event.target.value })}
          onBlur={(event) => {
            const handle = normalizeInstagramHandle(event.target.value);
            if (handle && event.target.value.trim() !== `@${handle}`) {
              update({ targetUrl: `@${handle}` });
              announce?.(t('campaignBuilder.entries.announce.igProfileOk', { handle: `@${handle}` }));
            }
            markTouched('targetUrl');
          }}
        />
        {profileHandle && !urlError && (
          <Recognized
            id={recognizedId}
            text={t(`${P}.igProfileOk`, { handle: `@${profileHandle}` })}
            href={instagramProfileUrl(profileHandle)}
            linkLabel={t(`${P}.igOpenProfile`)}
          />
        )}
      </>
    );
  };

  // --- Post (53–56) ---
  const post = isPost ? normalizeInstagramPost(item.targetUrl) : null;
  const postField = () => {
    const recognizedId = `${base}-ig-ok`;
    return (
      <>
        <Input
          id={urlId}
          type="url"
          inputMode="url"
          autoComplete="off"
          spellCheck={false}
          required
          className="font-mono text-sm"
          label={t(`${P}.igPost`)}
          hint={postBrandHint ? `${t(`${P}.igPostHint`)} ${postBrandHint}` : t(`${P}.igPostHint`)}
          placeholder={t(`${P}.igPostPlaceholder`)}
          leftAddon={<FontAwesomeIcon icon={faLink} aria-hidden="true" />}
          value={item.targetUrl}
          error={urlError}
          aria-describedby={post && !urlError ? recognizedId : undefined}
          onChange={(event) => update({ targetUrl: event.target.value })}
          onBlur={(event) => {
            const normalized = normalizeInstagramPost(event.target.value);
            if (normalized && event.target.value.trim() !== normalized.url) {
              update({ targetUrl: normalized.url });
              announce?.(t('campaignBuilder.entries.announce.igPostOk'));
            }
            markTouched('targetUrl');
          }}
        />
        {post && !urlError && (
          <Recognized
            id={recognizedId}
            text={(
              <>
                {t(post.kind === 'reel' ? `${P}.igReelOk` : `${P}.igPostOk`, { url: '' })}
                <span className="font-mono">{instagramDisplayUrl(post.url)}</span>
              </>
            )}
            href={post.url}
            linkLabel={t(`${P}.igOpenPost`)}
          />
        )}
        {postProfileMissing && brand && (
          <BrandMissingAlert
            state={brand}
            network={BRAND_NETWORK_INSTAGRAM}
            networkName={entryNetworkName(t, type, brand)}
          />
        )}
      </>
    );
  };

  // --- Keyword (54) ---
  const keyword = item.entryLabel ?? '';
  const keywordField = (
    <Input
      id={labelId}
      maxLength={INSTAGRAM_LABEL_MAX_LENGTH}
      label={t(`${P}.igKeyword`)}
      hint={`${t(`${P}.igKeywordHint`)} ${keyword.length}/${INSTAGRAM_LABEL_MAX_LENGTH}`}
      placeholder={t(`${P}.igKeywordPlaceholder`)}
      value={keyword}
      error={labelError}
      onChange={(event) => update({ entryLabel: event.target.value })}
      onBlur={() => markTouched('entryLabel')}
    />
  );

  // --- Minimum of friends (55): 5 native radios as pills, default 2 ---
  const minMentions = typeof item.minMentions === 'number' ? item.minMentions : INSTAGRAM_MIN_MENTIONS_DEFAULT;
  const minHintId = `${base}-min-hint`;
  const minMentionsField = (
    <fieldset
      id={fieldId('minMentions')}
      tabIndex={-1}
      className="flex min-w-0 flex-col gap-2 rounded-sm focus:outline-none"
      aria-describedby={minHintId}
    >
      <legend className="mb-1 text-sm font-semibold text-foreground">{t(`${P}.igMinMentions`)}</legend>
      <div className="flex flex-wrap gap-2">
        {MIN_MENTIONS_OPTIONS.map((value) => {
          const inputId = `${base}-min-${value}`;
          const checked = minMentions === value;
          return (
            <label
              key={value}
              htmlFor={inputId}
              className={cn(
                'flex min-h-11 min-w-11 cursor-pointer items-center justify-center gap-1.5 rounded-full bg-surface px-3',
                'text-base font-semibold tabular-nums text-foreground',
                'has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-ring',
                checked ? 'border-2 border-primary bg-primary-subtle' : 'border border-input hover:bg-surface-2',
              )}
            >
              <input
                id={inputId}
                type="radio"
                name={`${base}-min`}
                value={value}
                checked={checked}
                onChange={() => update({ minMentions: value })}
                className="sr-only"
              />
              {checked && <FontAwesomeIcon icon={faCheck} className="text-xs" aria-hidden="true" />}
              {value}
            </label>
          );
        })}
      </div>
      <p id={minHintId} className="text-sm text-muted-foreground">{t(`${P}.igMinMentionsHint`, { count: minMentions })}</p>
    </fieldset>
  );

  // --- Publish post (57): hashtags + mention in "O que o post precisa ter", then the instructions ---
  // "Informe pelo menos uma hashtag ou um perfil a mencionar." goes at the end of the group (§12.2).
  const groupError = isPublish && labelError && !(item.entryLabel ?? '').trim() && !item.targetUrl.trim()
    ? labelError
    : undefined;
  const groupErrorId = `${base}-ig-group-error`;
  const groupHintId = `${base}-ig-group-hint`;
  const publishFields = (
    <>
      <fieldset
        aria-describedby={describedBy(groupHintId, groupError ? groupErrorId : null)}
        className={cn(
          'flex min-w-0 flex-col gap-5 rounded-md p-3',
          groupError ? 'border-2 border-danger' : 'border border-border',
        )}
      >
        <legend className="px-1 text-sm font-semibold text-foreground">{t(`${P}.igPostRequirements`)}</legend>
        <p id={groupHintId} className="-mt-2 text-sm text-muted-foreground">{t(`${P}.igPostRequirementsHint`)}</p>
        <Input
          id={labelId}
          maxLength={INSTAGRAM_LABEL_MAX_LENGTH}
          autoCapitalize="none"
          spellCheck={false}
          label={t(`${P}.igHashtags`)}
          hint={t(`${P}.igHashtagsHint`)}
          placeholder={t(`${P}.igHashtagsPlaceholder`)}
          leftAddon={<FontAwesomeIcon icon={faHashtag} aria-hidden="true" />}
          value={item.entryLabel ?? ''}
          error={groupError ? undefined : labelError}
          onChange={(event) => update({ entryLabel: event.target.value })}
          onBlur={(event) => {
            const formatted = formatHashtagsInput(event.target.value);
            if (formatted !== event.target.value) update({ entryLabel: formatted });
            markTouched('entryLabel');
          }}
        />
        {profileField()}
        {groupError && (
          <p id={groupErrorId} className="flex items-start gap-1.5 text-sm font-medium text-danger">
            <FontAwesomeIcon icon={faCircleExclamation} className="mt-0.5" aria-hidden="true" />
            <span>{groupError}</span>
          </p>
        )}
      </fieldset>
      <Textarea
        id={fieldId('instructions')}
        rows={2}
        maxLength={ENTRY_INSTRUCTIONS_MAX_LENGTH}
        showCount
        label={t(`${P}.igInstructions`)}
        hint={t(`${P}.igInstructionsHint`)}
        value={item.instructions ?? ''}
        error={errorText('instructions')}
        onChange={(event) => update({ instructions: event.target.value })}
        onBlur={() => markTouched('instructions')}
      />
    </>
  );

  // Feature 014 (brands.md §9.3): follow/visit profile always use the brand profile.
  const brandProfile = brand && isBrandProfileForced(type) ? (
    <BrandTargetField
      item={item}
      state={brand}
      fieldId={fieldId}
      errorText={errorText}
      update={update}
      renderContentInput={() => profileField()}
    />
  ) : null;

  return (
    <>
      {isPublish ? publishFields : isPost ? postField() : brandProfile ?? profileField()}
      {type === ENTRY_ACTION_TYPE.INSTAGRAM_COMMENT && keywordField}
      {type === ENTRY_ACTION_TYPE.INSTAGRAM_TAG_FRIENDS && minMentionsField}
    </>
  );
};

export default InstagramFields;
