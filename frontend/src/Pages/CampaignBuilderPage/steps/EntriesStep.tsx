import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  fa1, faArrowDown, faArrowUp, faAsterisk, faChevronUp, faCircleCheck, faCircleExclamation, faCircleXmark,
  faHourglassHalf, faListCheck, faLock, faPen, faPlus, faRotate, faTrash, faTriangleExclamation,
} from '@fortawesome/free-solid-svg-icons';
import { Link, useNavigate } from 'react-router-dom';
import { toast } from 'sonner';
import { PLAN_PAGE_URL } from '../../../Components/PlanLimitNotice';
import { useOptionalBilling } from '../../../hooks/useBilling';
import { PAID_ONLY_ENTRY_TYPES } from '../../../types/billing';
import { Alert, Badge, Button, Checkbox, Input, cn, focusRing, textLinkClasses, useConfirm } from '../../../Components/ui';
import EntryActionPicker from '../../../Components/EntryActionPicker';
import InstagramBadge from '../../../Components/InstagramBadge';
import {
  DEFAULT_ENTRY_ACTION_ICON, ENTRY_ACTION_TYPE, getEntryAction, getEntryActionKind,
  isMandatoryForbiddenEntryAction, isModeratedEntryAction, isOnceOnlyEntryAction, isSinglePerCampaignEntryAction,
  supportsBrandProfile, usesBrandProfile,
} from '../../../Services/entryActionCatalog';
import {
  brandPageHref, brandTargetUrl, displayUrl, toEntryBrandContext, type EntryBrandState,
} from '../../../Services/brandTarget';
import { BOLD_MARK, withBoldValue } from '../../../Components/EmailConfirmationBanner';
import { entryNetworkName } from './BrandTargetField';
import NewTabLink from './NewTabLink';
import { INSTAGRAM_MIN_MENTIONS_DEFAULT, firstInvalidHashtag } from '../../../Services/instagram';
import { FixedLine } from './InstagramFields';
import { createSurvey } from '../../../Services/entrySurvey';
import {
  ENTRY_TITLE_MAX_LENGTH, maxEntryPoints, unreachableUnlockTotal, validateEntryMethod,
  type EntryMethodErrorCode, type EntryMethodErrors, type EntryMethodField, type EntryValidationContext,
} from '../../../Services/entryMethodValidation';
import { formatInstant } from '../../../Services/calendarLinks';
import { parseUtcDate } from '../../../Services/apiHelpers';
import type { EntryMethodFormItem } from '../../../types/campaignEntry';
import EntryKindFields, { type EntryStepCampaign } from './EntryKindFields';
import { instagramSummaryExtra, level3SummaryExtra, summaryPointsText } from './entrySummary';

export type { EntryStepCampaign } from './EntryKindFields';

export interface EntriesStepProps {
  items: EntryMethodFormItem[];
  onChange: (items: EntryMethodFormItem[]) => void;
  /** Shows every error (after "Próximo" or on Review), not only those of fields already left. */
  showAllErrors?: boolean;
  /**
   * Campaign being built ("Adicionar à agenda": title placeholder, timezone and the campaign end
   * used when the event has no dates). Without it, the "no date at all" rule is not checked here.
   */
  campaign?: EntryStepCampaign;
  /**
   * Feature 014: brand of the campaign (brands.md §9). With it, new tasks start in "Perfil da
   * marca", the links follow the brand rules and the step shows where they come from.
   */
  brand?: EntryBrandState;
  /**
   * Feature 014: refusals of the last save per task key (`BRAND_PROFILE_MISSING`,
   * `URL_NOT_FROM_BRAND`), shown on the task link until the task changes.
   */
  serverErrors?: Readonly<Record<string, EntryMethodErrorCode>>;
}

let entryKeyCounter = 0;

/** Local key for a new item (React key and element ids). */
export const newEntryKey = (): string => `new-${++entryKeyCounter}`;

const ADD_BUTTON_ID = 'entries-add-button';

/** Element ids of an item's controls. */
const fieldId = (key: string, field: EntryMethodField | 'daily' | 'mandatory' | 'name' | 'up' | 'down' | 'edit'): string => {
  const suffix: Record<string, string> = {
    title: 'title', entries: 'points', targetUrl: 'url', unlockAfterPoints: 'unlock', entryType: 'name',
    instructions: 'instructions', entryLabel: 'label', entryValue: 'code', eventStartAt: 'event-start',
    eventEndAt: 'event-end', referralLimit: 'referral-limit', minPreviousCampaigns: 'min-previous',
    minMentions: 'min-mentions',
    // The survey error goes to the "Perguntas" heading of the editor (tabIndex -1).
    survey: 'survey-title',
    daily: 'daily', mandatory: 'mandatory', name: 'name', up: 'up', down: 'down', edit: 'edit',
  };
  return `entry-${key}-${suffix[field]}`;
};

/** Card of a choice the action does not allow: disabled checkbox, lock and the reason in text (§10.2). */
const LockedChoice = ({ id, label, reason }: { id: string; label: string; reason: string }) => (
  <div className="flex flex-col gap-1">
    <label
      htmlFor={id}
      className="flex min-h-11 cursor-default items-start gap-3 rounded-md border border-dashed border-border bg-surface-2 p-3"
    >
      <input
        id={id}
        type="checkbox"
        checked={false}
        disabled
        readOnly
        aria-describedby={`${id}-reason`}
        className="mt-0.5 size-5 shrink-0 rounded-sm border-input accent-primary"
      />
      <span className="text-base text-foreground">
        <span className="inline-flex items-center gap-2 font-semibold">
          <FontAwesomeIcon icon={faLock} aria-hidden="true" />
          {label}
        </span>
        <span id={`${id}-reason`} className="block text-sm text-muted-foreground">{reason}</span>
      </span>
    </label>
  </div>
);

/** Parses a number input: empty → NaN (reported as an error, never sent). */
const parseNumber = (value: string): number => (value.trim() === '' ? Number.NaN : Number(value));

const numberValue = (value: number): number | string => (Number.isFinite(value) ? value : '');

/** "Métodos de pontuar" step of the campaign builder (docs/design/entry-methods.md §1). */
const EntriesStep = ({ items, onChange, showAllErrors = false, campaign, brand, serverErrors }: EntriesStepProps) => {
  const { t, i18n } = useTranslation();
  const navigate = useNavigate();
  // Feature 017 (pricing.md §5.5): Free plan → Instagram 2, 53–57 are paid only in the picker.
  // Unknown plan (subscription not loaded) → nothing blocked here; the API still refuses (`social`).
  const subscription = useOptionalBilling()?.subscription ?? null;
  const paidOnlyTypes: readonly number[] = subscription && !subscription.limits.allSocialActions ? PAID_ONLY_ENTRY_TYPES : [];
  const context: EntryValidationContext = {
    ...(campaign ? { campaignEndTime: campaign.endTime } : {}),
    brand: toEntryBrandContext(brand),
  };
  const brandNetworks = brand?.networks ?? [];

  /** Errors of a task: the local rules plus the last server refusal of its link (feature 014). */
  const allErrors = (item: EntryMethodFormItem): EntryMethodErrors => {
    const errors = validateEntryMethod(item, context);
    const server = serverErrors?.[item.key];
    if (server && !errors.targetUrl) return { ...errors, targetUrl: server };
    return errors;
  };

  /**
   * Feature 014 (brands.md §9.5): summary of a task that uses the brand profile; `missing` when the
   * brand does not have it. Null when the task does not use the brand profile.
   */
  const brandSummary = (item: EntryMethodFormItem): { text: string; missing: boolean } | null => {
    if (!brand?.ready || !usesBrandProfile(item, brandNetworks)) return null;
    const url = brandTargetUrl(item.entryType, brand.brand, brandNetworks);
    if (!brand.brand) return null;
    return url
      ? { text: t('campaignBuilder.entries.target.summaryProfile', { url: displayUrl(url) }), missing: false }
      : { text: t('campaignBuilder.entries.target.summaryMissing'), missing: true };
  };
  const confirm = useConfirm();
  const [pickerOpen, setPickerOpen] = useState(false);
  const [touched, setTouched] = useState<ReadonlySet<string>>(() => new Set());
  const [announcement, setAnnouncement] = useState('');
  /** Accordion: at most one task shows the full form ("Editar" opens it, closing any other).
   *  Every task starts collapsed, including one just added. `null` means every task is collapsed. */
  const [expandedKey, setExpandedKey] = useState<string | null>(null);
  /** Element focused after the next render (move, remove, add, expand/collapse). */
  const pendingFocusRef = useRef<string | null>(null);
  /** Element focused when the picker finishes closing (overrides Radix's return to the opener). */
  const focusAfterPickerRef = useRef<string | null>(null);

  useEffect(() => {
    const id = pendingFocusRef.current;
    if (!id) return;
    pendingFocusRef.current = null;
    document.getElementById(id)?.focus();
  }, [items, expandedKey]);

  const actionName = (entryType: number): string => {
    const action = getEntryAction(entryType);
    return action ? t(`entryActions.${action.key}.name`) : t('campaignBuilder.entries.unknownAction');
  };

  const itemLabel = (item: EntryMethodFormItem, index: number): string =>
    item.title.trim() || t('campaignBuilder.entries.untitled', { number: index + 1 });

  /** `datetime-local` value shown with its own digits (it is wall time of the campaign). */
  const formatWallTime = (wall: string): string => {
    const instant = parseUtcDate(wall);
    return Number.isNaN(instant) ? wall : formatInstant(instant, 'UTC', i18n.language);
  };

  /**
   * Collapsed summary (components.md §28.3): link actions start with the link; the others with the
   * label, plus the own data of the kind at the end. The secret code never appears ("Código definido").
   */
  const summaryParts = (item: EntryMethodFormItem): { headline: string | null; extra: string | null } => {
    const p = 'campaignBuilder.entries';
    const title = item.title.trim() || null;
    const label = (item.entryLabel ?? '').trim();
    const byBrand = brandSummary(item);
    switch (getEntryAction(item.entryType)?.kind ?? null) {
      case 'link': {
        if (byBrand) return { headline: byBrand.text, extra: null };
        // Second line: the target URL (or a "no URL yet" note) instead of the label.
        const url = item.targetUrl.trim();
        if (url) return { headline: url, extra: null };
        return {
          headline: t(item.entryType === ENTRY_ACTION_TYPE.VISIT_PAGE ? `${p}.summaryNoUrl` : `${p}.summaryNoLink`),
          extra: null,
        };
      }
      case 'custom':
        return { headline: title, extra: (item.instructions ?? '').trim() || t(`${p}.summaryInstructionsMissing`) };
      case 'question':
        return { headline: title, extra: label ? t(`${p}.summaryQuestion`, { question: label }) : t(`${p}.summaryQuestionMissing`) };
      case 'secretCode':
        return { headline: title, extra: (item.entryValue ?? '').trim() ? t(`${p}.summaryCodeSet`) : t(`${p}.summaryCodeMissing`) };
      case 'wallet':
        return { headline: title, extra: label ? t(`${p}.summaryNetwork`, { network: label }) : t(`${p}.summaryAnyNetwork`) };
      case 'calendar': {
        const when = (item.eventStartAt ?? '').trim() || (item.eventEndAt ?? '').trim();
        if (when) return { headline: title, extra: t(`${p}.summaryEvent`, { date: formatWallTime(when) }) };
        const noCampaignEnd = !!campaign && !campaign.endTime.trim();
        return { headline: title, extra: t(noCampaignEnd ? `${p}.summaryEventMissing` : `${p}.summaryEventCampaignEnd`) };
      }
      case 'instagram': {
        // Feature 011 (entry-methods.md §12.7): target · extra.
        if (byBrand) return { headline: title, extra: byBrand.text };
        const instagram = instagramSummaryExtra(item, t);
        return { headline: title, extra: instagram ? instagram.text : null };
      }
      default: {
        // Level 3 (entry-methods.md §10.8): limit, consent, what to send, proof, questions, minimum.
        const level3 = level3SummaryExtra(item, t);
        return { headline: title, extra: level3 ? level3.text : null };
      }
    }
  };

  /**
   * Types allowed once per campaign already in the list (referral, confirm e-mail, e-mail invite):
   * the picker shows "Já adicionada" (§10.7).
   */
  const singleTypesAdded = [...new Set(
    items.map((item) => item.entryType).filter(isSinglePerCampaignEntryAction),
  )];

  const markTouched = (key: string, field: EntryMethodField) => {
    setTouched((prev) => {
      const id = `${key}:${field}`;
      if (prev.has(id)) return prev;
      const next = new Set(prev);
      next.add(id);
      return next;
    });
  };

  const visibleErrors = (item: EntryMethodFormItem): EntryMethodErrors => {
    const all = allErrors(item);
    if (showAllErrors) return all;
    const shown: EntryMethodErrors = {};
    (Object.keys(all) as EntryMethodField[]).forEach((field) => {
      if (touched.has(`${item.key}:${field}`)) shown[field] = all[field];
    });
    // A server refusal is always shown (the organizer just tried to save).
    const server = serverErrors?.[item.key];
    if (server && all.targetUrl === server) shown.targetUrl = server;
    return shown;
  };

  const errorText = (errors: EntryMethodErrors, field: EntryMethodField, item?: EntryMethodFormItem): string | undefined => {
    const code = errors[field];
    if (!code) return undefined;
    // "Hashtag inválida: “{tag}”." names the token in fault (entry-methods.md §12.6).
    if (code === 'igHashtagInvalid') {
      return t('campaignBuilder.entries.errors.igHashtagInvalid', { tag: firstInvalidHashtag(item?.entryLabel) ?? '' });
    }
    // Feature 014: the brand refusals name the network and the brand.
    if (code === 'brandProfileMissing' || code === 'brandSiteMissing' || code === 'urlNotFromBrand') {
      return t(`campaignBuilder.entries.errors.${code}`, {
        network: item ? entryNetworkName(t, item.entryType, brand) : '',
        brand: brand?.brand?.name ?? '',
      });
    }
    return t(`campaignBuilder.entries.errors.${code}`);
  };

  const update = (key: string, patch: Partial<EntryMethodFormItem>) => {
    onChange(items.map((item) => (item.key === key ? { ...item, ...patch } : item)));
  };

  /** Opens one task's full form (closing any other); focuses the first field when opening, the toggle when closing. */
  const toggleExpanded = (key: string) => {
    const willOpen = expandedKey !== key;
    setExpandedKey(willOpen ? key : null);
    pendingFocusRef.current = willOpen ? fieldId(key, 'title') : fieldId(key, 'edit');
  };

  /** Feature 017: a paid-only action chosen on the Free plan → same toast as the API `social` refusal. */
  const notifyPaidOnly = () => {
    toast.warning(t('planLimit.social.body'), {
      action: { label: t('planLimit.seePlans'), onClick: () => navigate(PLAN_PAGE_URL) },
    });
  };

  const handleSelect = (type: number) => {
    if (paidOnlyTypes.includes(type)) { notifyPaidOnly(); return; }
    const action = getEntryAction(type);
    if (!action?.available) return;
    if (singleTypesAdded.includes(type)) return;
    const item: EntryMethodFormItem = {
      key: newEntryKey(),
      entryType: type,
      title: t(`entryActions.${action.key}.defaultLabel`),
      entries: 1,
      daily: false,
      mandatory: false,
      unlockAfterPoints: 0,
      targetUrl: '',
      entryLabel: '',
      entryValue: '',
      instructions: '',
      eventStartAt: '',
      eventEndAt: '',
      // Level 3 defaults: no referral limit, 1 previous campaign, a survey with one question.
      referralLimit: null,
      minPreviousCampaigns: action.kind === 'loyalty' ? 1 : null,
      survey: action.kind === 'survey' ? createSurvey() : null,
      // Feature 011: 2 friends by default (55).
      minMentions: type === ENTRY_ACTION_TYPE.INSTAGRAM_TAG_FRIENDS ? INSTAGRAM_MIN_MENTIONS_DEFAULT : null,
      stats: null,
      // Feature 014 (brands.md §9.2): with a brand, new tasks start in "Perfil da marca".
      ...(brand ? { useBrandProfile: supportsBrandProfile(type, brandNetworks) } : {}),
    };
    // The new task comes in collapsed; focus lands on its heading (the "Editar" button is next to it).
    const nameId = fieldId(item.key, 'name');
    pendingFocusRef.current = nameId;
    focusAfterPickerRef.current = nameId;
    setExpandedKey(null);
    onChange([...items, item]);
    setAnnouncement(t('campaignBuilder.entries.announce.added', { label: item.title, position: items.length + 1 }));
  };

  const handlePickerCloseAutoFocus = (event: Event) => {
    const id = focusAfterPickerRef.current;
    if (!id) return;
    focusAfterPickerRef.current = null;
    const target = document.getElementById(id);
    if (target) {
      event.preventDefault();
      target.focus();
    }
  };

  const move = (index: number, delta: -1 | 1) => {
    const target = index + delta;
    if (target < 0 || target >= items.length) return;
    const next = [...items];
    const [item] = next.splice(index, 1);
    next.splice(target, 0, item);
    pendingFocusRef.current = fieldId(item.key, delta < 0 ? 'up' : 'down');
    onChange(next);
    setAnnouncement(t('campaignBuilder.entries.announce.moved', {
      label: itemLabel(item, index), position: target + 1, total: items.length,
    }));
  };

  const remove = async (index: number) => {
    const item = items[index];
    const label = itemLabel(item, index);
    const confirmed = await confirm({
      title: t('campaignBuilder.entries.removeConfirmTitle'),
      description: t('campaignBuilder.entries.removeConfirmDescription', { label }),
      confirmLabel: t('campaignBuilder.entries.remove'),
      cancelLabel: t('shared.cancel'),
      tone: 'danger',
    });
    if (!confirmed) return;
    const neighbour = items[index + 1] ?? items[index - 1];
    pendingFocusRef.current = neighbour ? fieldId(neighbour.key, 'name') : ADD_BUTTON_ID;
    onChange(items.filter((other) => other.key !== item.key));
    setAnnouncement(t('campaignBuilder.entries.announce.removed', { label }));
  };

  const addButton = (variant: 'primary' | 'outline') => (
    <Button
      id={ADD_BUTTON_ID}
      variant={variant}
      aria-haspopup="dialog"
      className={variant === 'outline' ? 'self-start' : undefined}
      leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}
      onClick={() => setPickerOpen(true)}
    >
      {t('campaignBuilder.entries.add')}
    </Button>
  );

  // Fields with an error, for the "fix before publishing" alert (shown after "Próximo").
  const errorLinks = showAllErrors
    ? items.flatMap((item, index) => {
      const errors = allErrors(item);
      return (Object.keys(errors) as EntryMethodField[])
        .filter((field) => field !== 'entryType')
        .map((field) => ({
          id: fieldId(item.key, field),
          text: `${index + 1}. ${itemLabel(item, index)}: ${errorText(errors, field, item)}`,
        }));
    })
    : [];

  const totalPoints = maxEntryPoints(items);
  const hasDaily = items.some((item) => item.daily);

  return (
    // Grids follow the step card (`@container/form` in CampaignBuilderPage), builder-layout.md §4.2.
    <div className="flex min-w-0 flex-col gap-5">
      <p className="sr-only" aria-live="polite">{announcement}</p>

      {/* Feature 014 (brands.md §6.6): where the profiles and links come from. */}
      {brand?.ready && (brand.brand ? (
        <div className="flex flex-wrap items-center gap-x-3 gap-y-1 rounded-md border border-border bg-surface-2 px-3 py-1 text-sm text-foreground">
          <span className="min-w-0">
            {withBoldValue(t('campaignBuilder.entries.brandOrigin', { brand: BOLD_MARK }), brand.brand.name)}
          </span>
          <NewTabLink href={brandPageHref(brand.brand.brandId)} className="ml-auto">
            {t('campaignBuilder.basic.brandEdit')}
          </NewTabLink>
        </div>
      ) : (
        <Alert
          variant="warning"
          action={brand.onGoToBasic ? (
            <Button variant="outline" size="sm" onClick={brand.onGoToBasic}>
              {t('campaignBuilder.entries.goToBasic')}
            </Button>
          ) : undefined}
        >
          {t('campaignBuilder.entries.noBrand')}
        </Alert>
      ))}

      {errorLinks.length > 0 && (
        <Alert variant="warning" title={t('campaignBuilder.entries.stepAlert')}>
          <ul className="flex flex-col">
            {errorLinks.map((link) => (
              <li key={link.id}>
                <button
                  type="button"
                  className={cn('min-h-11 cursor-pointer rounded-sm text-left font-semibold underline underline-offset-2', focusRing)}
                  onClick={() => document.getElementById(link.id)?.focus()}
                >
                  {link.text}
                </button>
              </li>
            ))}
          </ul>
        </Alert>
      )}

      {items.length === 0 ? (
        <div className="flex flex-col items-center gap-4 rounded-md border-2 border-dashed border-input bg-background px-4 py-8 text-center">
          <span
            aria-hidden="true"
            className="grid size-14 place-items-center rounded-full bg-accent text-2xl text-accent-foreground shadow-pop-sm"
          >
            <FontAwesomeIcon icon={faListCheck} />
          </span>
          <h3 className="font-display text-xl font-bold">{t('campaignBuilder.entries.emptyTitle')}</h3>
          <ol className="grid w-full max-w-2xl gap-3 text-left text-sm @2xl/form:grid-cols-3">
            {[1, 2, 3].map((n) => (
              <li key={n} className="flex min-w-0 items-start gap-2">
                <span
                  aria-hidden="true"
                  className="grid size-7 shrink-0 place-items-center rounded-full bg-secondary font-semibold text-secondary-foreground tabular-nums"
                >
                  {n}
                </span>
                <span>{t(`campaignBuilder.entries.emptyStep${n}`)}</span>
              </li>
            ))}
          </ol>
          <p className="max-w-md text-sm text-muted-foreground">{t('campaignBuilder.entries.emptyHint')}</p>
          {addButton('primary')}
        </div>
      ) : (
        <>
          <div className="flex flex-wrap items-baseline justify-between gap-2">
            <h3 className="font-display text-lg font-bold">
              {t('campaignBuilder.entries.listTitle')}{' '}
              <span className="text-muted-foreground tabular-nums">({items.length})</span>
            </h3>
            <p className="text-sm text-muted-foreground tabular-nums">
              {t('campaignBuilder.entries.maxPoints', { count: totalPoints })}
              {hasDaily && ` ${t('campaignBuilder.entries.maxPointsDaily')}`}
            </p>
          </div>

          <ol className="flex flex-col gap-4">
            {items.map((item, index) => {
              const label = itemLabel(item, index);
              const errors = visibleErrors(item);
              const hasErrors = Object.keys(errors).length > 0;
              const unreachable = unreachableUnlockTotal(item, items);
              const warningId = `entry-${item.key}-unlock-warning`;
              const summaryId = `entry-${item.key}-summary`;
              const nameId = fieldId(item.key, 'name');
              const icon = getEntryAction(item.entryType)?.icon ?? DEFAULT_ENTRY_ACTION_ICON;
              const isFirst = index === 0;
              const isLast = index === items.length - 1;
              // Accordion: only the task in `expandedKey` shows the full form ("Editar" opens it,
              // closing any other). Validation errors (after "Próximo") force the form open.
              const open = expandedKey === item.key || (showAllErrors && hasErrors);
              const { headline, extra } = summaryParts(item);
              const kind = getEntryActionKind(item.entryType);
              const isReferral = kind === 'referral';
              const isInstagram = kind === 'instagram';
              const actionKey = getEntryAction(item.entryType)?.key ?? '';
              // Reasons in `fields.dailyLocked.<kind>` / `fields.mandatoryLocked.<kind>` (§10.2).
              const dailyLocked = isOnceOnlyEntryAction(item.entryType);
              const mandatoryLocked = isMandatoryForbiddenEntryAction(item.entryType);
              // Feature 011 (§12.7): counts of the Instagram and the moderated tasks, when there is any.
              const stats = item.stats;
              const statsTotal = stats ? stats.approved + stats.pending + stats.rejected : 0;
              const showsStats = !!stats && statsTotal > 0 && (isInstagram || isModeratedEntryAction(item.entryType));
              const statsId = `entry-${item.key}-stats`;
              const summary = [
                headline,
                Number.isFinite(item.entries) ? summaryPointsText(item, t) : null,
                item.daily ? t('campaignBuilder.entries.fields.daily') : null,
                item.mandatory ? t('campaignBuilder.entries.fields.mandatory') : null,
                extra,
              ].filter(Boolean).join(' · ');

              return (
                <li key={item.key} id={`entry-${item.key}`}>
                  <fieldset
                    aria-labelledby={nameId}
                    aria-describedby={showsStats ? `${summaryId} ${statsId}` : summaryId}
                    className={cn(
                      'min-w-0 rounded-lg border bg-surface shadow-sm',
                      hasErrors ? 'border-danger' : 'border-border',
                    )}
                  >
                    <div className={cn('flex flex-wrap items-center gap-3 px-4 py-3', open && 'border-b border-border')}>
                      <span
                        aria-hidden="true"
                        className={cn(
                          'relative grid size-10 shrink-0 place-items-center rounded-md text-lg',
                          // Instagram (§12.1): tile in `primary` + the faInstagram badge, never the brand color.
                          isInstagram ? 'bg-primary text-primary-foreground ring-1 ring-inset ring-foreground/10' : 'bg-muted',
                        )}
                      >
                        <FontAwesomeIcon icon={icon} />
                        {isInstagram && <InstagramBadge />}
                      </span>
                      <div className="min-w-0 flex-1">
                        <h4
                          id={nameId}
                          tabIndex={-1}
                          className={cn('rounded-sm font-display text-base font-bold', focusRing)}
                        >
                          <span className="text-muted-foreground tabular-nums">{index + 1}.</span> {actionName(item.entryType)}
                        </h4>
                        <p id={summaryId} className="truncate text-sm text-muted-foreground">{summary}</p>
                        {showsStats && stats && (
                          <p id={statsId} className="mt-1 flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-foreground">
                            {/* Zero counts are omitted; the "·" goes only between two shown counts. */}
                            {stats.approved > 0 && (
                              <span className="inline-flex items-center gap-1.5">
                                <FontAwesomeIcon icon={faCircleCheck} className="text-success" aria-hidden="true" />
                                <span className="tabular-nums">{t('campaignBuilder.entries.stats.approved', { count: stats.approved })}</span>
                              </span>
                            )}
                            {stats.pending > 0 && (
                              <>
                                {stats.approved > 0 && <span aria-hidden="true" className="text-muted-foreground">·</span>}
                                {campaign?.campaignId ? (
                                  <Link
                                    to={`/campaigns/${campaign.campaignId}/participants?tab=envios`}
                                    className={cn(textLinkClasses, 'inline-flex min-h-11 items-center gap-1.5')}
                                  >
                                    <FontAwesomeIcon icon={faHourglassHalf} className="text-warning" aria-hidden="true" />
                                    <span className="tabular-nums">{t('campaignBuilder.entries.stats.pending', { count: stats.pending })}</span>
                                    <span className="sr-only"> {t('campaignBuilder.entries.stats.openSubmissions')}</span>
                                  </Link>
                                ) : (
                                  <span className="inline-flex items-center gap-1.5">
                                    <FontAwesomeIcon icon={faHourglassHalf} className="text-warning" aria-hidden="true" />
                                    <span className="tabular-nums">{t('campaignBuilder.entries.stats.pending', { count: stats.pending })}</span>
                                  </span>
                                )}
                              </>
                            )}
                            {stats.rejected > 0 && (
                              <>
                                {(stats.approved > 0 || stats.pending > 0) && (
                                  <span aria-hidden="true" className="text-muted-foreground">·</span>
                                )}
                                <span className="inline-flex items-center gap-1.5">
                                  <FontAwesomeIcon icon={faCircleXmark} className="text-danger" aria-hidden="true" />
                                  <span className="tabular-nums">{t('campaignBuilder.entries.stats.rejected', { count: stats.rejected })}</span>
                                </span>
                              </>
                            )}
                          </p>
                        )}
                      </div>
                      {hasErrors ? (
                        <Badge variant="danger" icon={<FontAwesomeIcon icon={faCircleExclamation} />}>
                          {t('campaignBuilder.entries.hasErrors')}
                        </Badge>
                      ) : brandSummary(item)?.missing && (
                        // Feature 014 (§9.5): the brand lacks the profile this task uses.
                        <Badge variant="danger" icon={<FontAwesomeIcon icon={faCircleExclamation} />}>
                          {t('campaignBuilder.entries.target.summaryMissing')}
                        </Badge>
                      )}
                      <div
                        // Below @md/form the actions take their own line, aligned to the right.
                        className="ml-auto flex items-center gap-1 @max-md/form:basis-full @max-md/form:justify-end"
                        role="group"
                        aria-label={t('campaignBuilder.entries.actionsGroup', { number: index + 1 })}
                      >
                        <Button
                          id={fieldId(item.key, 'up')}
                          variant="ghost"
                          size="icon"
                          aria-disabled={isFirst || undefined}
                          aria-label={t('campaignBuilder.entries.moveUp', { label })}
                          className="aria-disabled:cursor-default"
                          onClick={() => move(index, -1)}
                        >
                          <FontAwesomeIcon icon={faArrowUp} aria-hidden="true" />
                        </Button>
                        <Button
                          id={fieldId(item.key, 'down')}
                          variant="ghost"
                          size="icon"
                          aria-disabled={isLast || undefined}
                          aria-label={t('campaignBuilder.entries.moveDown', { label })}
                          className="aria-disabled:cursor-default"
                          onClick={() => move(index, 1)}
                        >
                          <FontAwesomeIcon icon={faArrowDown} aria-hidden="true" />
                        </Button>
                        <Button
                          id={fieldId(item.key, 'edit')}
                          variant="ghost"
                          size="sm"
                          className="ml-1"
                          aria-expanded={open}
                          aria-controls={`entry-${item.key}-form`}
                          aria-label={open
                            ? t('campaignBuilder.entries.collapseNamed', { label })
                            : t('campaignBuilder.entries.editNamed', { label })}
                          leftIcon={<FontAwesomeIcon icon={open ? faChevronUp : faPen} aria-hidden="true" />}
                          onClick={() => toggleExpanded(item.key)}
                        >
                          {open ? t('campaignBuilder.entries.collapse') : t('campaignBuilder.entries.edit')}
                        </Button>
                        <Button
                          variant="ghost"
                          size="sm"
                          className="text-danger hover:bg-danger-subtle"
                          aria-label={t('campaignBuilder.entries.removeNamed', { label })}
                          leftIcon={<FontAwesomeIcon icon={faTrash} aria-hidden="true" />}
                          onClick={() => { void remove(index); }}
                        >
                          {t('campaignBuilder.entries.remove')}
                        </Button>
                      </div>
                    </div>

                    {open && (
                    <div id={`entry-${item.key}-form`} className="flex flex-col gap-5 p-4 @lg/form:p-5">
                      {errors.entryType && (
                        <Alert variant="danger">{errorText(errors, 'entryType')}</Alert>
                      )}
                      <div className="grid gap-5 @lg/form:grid-cols-[minmax(0,1fr)_9rem]">
                        <Input
                          id={fieldId(item.key, 'title')}
                          label={t('campaignBuilder.entries.fields.title')}
                          hint={t('campaignBuilder.entries.fields.titleHint')}
                          required
                          maxLength={ENTRY_TITLE_MAX_LENGTH}
                          value={item.title}
                          error={errorText(errors, 'title')}
                          onChange={(e) => update(item.key, { title: e.target.value })}
                          onBlur={() => markTouched(item.key, 'title')}
                        />
                        <Input
                          id={fieldId(item.key, 'entries')}
                          type="number"
                          min={1}
                          step={1}
                          inputMode="numeric"
                          className="tabular-nums"
                          label={isReferral
                            ? t('campaignBuilder.entries.fields.pointsPerReferral')
                            : kind === 'emailInvite'
                              ? t('campaignBuilder.entries.fields.pointsPerInvite')
                              : t('campaignBuilder.entries.fields.points')}
                          hint={isReferral
                            ? t('campaignBuilder.entries.fields.pointsPerReferralHint')
                            : kind === 'emailInvite'
                              ? t('campaignBuilder.entries.fields.pointsPerInviteHint')
                              : t('campaignBuilder.entries.fields.pointsHint')}
                          required
                          value={numberValue(item.entries)}
                          error={errorText(errors, 'entries')}
                          onChange={(e) => update(item.key, { entries: parseNumber(e.target.value) })}
                          onBlur={() => markTouched(item.key, 'entries')}
                        />
                      </div>

                      <EntryKindFields
                        item={item}
                        campaign={campaign}
                        fieldId={(field) => fieldId(item.key, field)}
                        errorText={(field) => errorText(errors, field, item)}
                        update={(patch) => update(item.key, patch)}
                        markTouched={(field) => markTouched(item.key, field)}
                        announce={setAnnouncement}
                        // While the brand data loads, the fields stay as before (no false warnings).
                        brand={brand?.ready ? brand : undefined}
                      />

                      <div className="grid gap-3 @xl/form:grid-cols-2 [&>*]:min-w-0">
                        {isInstagram && dailyLocked ? (
                          // Instagram follow/like/comment/tag (§12.5): "Diária" is not rendered; a fixed line says why.
                          <FixedLine
                            id={fieldId(item.key, 'daily')}
                            icon={fa1}
                            title={t('campaignBuilder.entries.fields.onceOnly')}
                            text={t(`campaignBuilder.entries.fields.onceOnlyReason.${actionKey}`)}
                          />
                        ) : dailyLocked ? (
                          // Referral, newsletter, loyalty bonus and the e-mail actions count once (server OnceOnlyTypes, §10.2).
                          <LockedChoice
                            id={fieldId(item.key, 'daily')}
                            label={t('campaignBuilder.entries.fields.daily')}
                            reason={t(`campaignBuilder.entries.fields.dailyLocked.${kind}`)}
                          />
                        ) : (
                          <Checkbox
                            id={fieldId(item.key, 'daily')}
                            variant="card"
                            label={(
                              <span className="inline-flex items-center gap-2 font-semibold">
                                <FontAwesomeIcon icon={faRotate} aria-hidden="true" />
                                {t('campaignBuilder.entries.fields.daily')}
                              </span>
                            )}
                            description={item.entryType === ENTRY_ACTION_TYPE.INSTAGRAM_PUBLISH_POST
                              ? t('campaignBuilder.entries.fields.dailyPublish')
                              : t('campaignBuilder.entries.fields.dailyHint')}
                            checked={item.daily}
                            onChange={(e) => update(item.key, { daily: e.target.checked })}
                          />
                        )}
                        {mandatoryLocked ? (
                          // The server refuses a mandatory referral / e-mail invite: the points come from friends, later.
                          <LockedChoice
                            id={fieldId(item.key, 'mandatory')}
                            label={t('campaignBuilder.entries.fields.mandatory')}
                            reason={t(`campaignBuilder.entries.fields.mandatoryLocked.${kind}`)}
                          />
                        ) : (
                          <Checkbox
                            id={fieldId(item.key, 'mandatory')}
                            variant="card"
                            label={(
                              <span className="inline-flex items-center gap-2 font-semibold">
                                <FontAwesomeIcon icon={faAsterisk} aria-hidden="true" />
                                {t('campaignBuilder.entries.fields.mandatory')}
                              </span>
                            )}
                            description={t('campaignBuilder.entries.fields.mandatoryHint')}
                            checked={item.mandatory}
                            // Checking or unchecking always resets the threshold to 0 (not the old value).
                            onChange={(e) => update(item.key, { mandatory: e.target.checked, unlockAfterPoints: 0 })}
                          />
                        )}
                      </div>

                      <div className="flex min-w-0 flex-col gap-2 @md/form:max-w-60">
                        <Input
                          id={fieldId(item.key, 'unlockAfterPoints')}
                          type="number"
                          min={0}
                          step={1}
                          inputMode="numeric"
                          className="tabular-nums"
                          label={t('campaignBuilder.entries.fields.unlock')}
                          hint={item.mandatory ? (
                            <span className="inline-flex items-center gap-1.5">
                              <FontAwesomeIcon icon={faLock} aria-hidden="true" />
                              {t('campaignBuilder.entries.fields.unlockMandatoryHint')}
                            </span>
                          ) : t('campaignBuilder.entries.fields.unlockHint')}
                          rightAddon={t('campaignBuilder.entries.fields.unlockSuffix')}
                          disabled={item.mandatory}
                          value={item.mandatory ? 0 : numberValue(item.unlockAfterPoints)}
                          error={errorText(errors, 'unlockAfterPoints')}
                          aria-describedby={unreachable !== null ? warningId : undefined}
                          onChange={(e) => update(item.key, { unlockAfterPoints: parseNumber(e.target.value) })}
                          onBlur={() => markTouched(item.key, 'unlockAfterPoints')}
                        />
                      </div>
                      {unreachable !== null && (
                        <p
                          id={warningId}
                          className="-mt-3 flex gap-2 rounded-md bg-warning-subtle px-3 py-2 text-sm text-foreground"
                        >
                          <FontAwesomeIcon icon={faTriangleExclamation} className="mt-0.5 text-warning" aria-hidden="true" />
                          <span>{t('campaignBuilder.entries.warnings.unreachable', { count: unreachable })}</span>
                        </p>
                      )}
                    </div>
                    )}
                  </fieldset>
                </li>
              );
            })}
          </ol>
          {addButton('outline')}
        </>
      )}

      <EntryActionPicker
        open={pickerOpen}
        onOpenChange={setPickerOpen}
        onSelect={handleSelect}
        onCloseAutoFocus={handlePickerCloseAutoFocus}
        alreadyAddedTypes={singleTypesAdded}
        paidOnlyTypes={paidOnlyTypes}
        onPaidOnlySelect={notifyPaidOnly}
        paidPlanAction={(
          <Link to={PLAN_PAGE_URL} className={textLinkClasses}>{t('planLimit.seePlans')}</Link>
        )}
      />
    </div>
  );
};

export default EntriesStep;
