import { useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faCartShopping, faCheck, faCircleCheck, faHandPointer, faLock, faMagnifyingGlass, faShapes, faShareNodes,
  type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { faInstagram } from '@fortawesome/free-brands-svg-icons';
import { Alert, Badge, Button, Input, Modal, ModalClose, cn, focusRing } from '../ui';
import { ENTRY_ACTION_CATALOG, entryActionTileStyle, groupByCategory } from '../../Services/entryActionCatalog';
import type { EntryActionCategory, EntryActionDefinition } from '../../types/entryAction';
import InstagramBadge from '../InstagramBadge';

const CATEGORY_ICONS: Record<EntryActionCategory, IconDefinition> = {
  // Feature 011 (entry-methods.md §12.8): "Instagram · 7", first in the list.
  instagram: faInstagram,
  social: faShareNodes,
  engagement: faHandPointer,
  purchase: faCartShopping,
  other: faShapes,
};

/** Case- and accent-insensitive normalization, for the search filter. */
const normalize = (value: string): string =>
  value.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();

const MOBILE_QUERY = '(max-width: 639.98px)';

/** Below `sm` the picker is a full-screen sheet (docs/design/entry-methods.md §2.3). */
const useIsMobile = (): boolean => {
  const [isMobile, setIsMobile] = useState<boolean>(() =>
    typeof window !== 'undefined' && typeof window.matchMedia === 'function' ? window.matchMedia(MOBILE_QUERY).matches : false);
  useEffect(() => {
    if (typeof window.matchMedia !== 'function') return undefined;
    const media = window.matchMedia(MOBILE_QUERY);
    const update = () => setIsMobile(media.matches);
    media.addEventListener('change', update);
    return () => media.removeEventListener('change', update);
  }, []);
  return isMobile;
};

export interface EntryActionPickerProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /** An available action was chosen (the picker closes itself). */
  onSelect: (type: number) => void;
  /** Passed to the Modal: `preventDefault()` keeps the focus set by the caller after a choice. */
  onCloseAutoFocus?: (event: Event) => void;
  /**
   * Available actions that cannot be added again (the referral: one per campaign). They show
   * "Já adicionada" and cannot be chosen (docs/design/entry-methods.md §10.7).
   */
  alreadyAddedTypes?: readonly number[];
  /**
   * Feature 017 (docs/design/pricing.md §5.5): actions outside the account plan (Instagram 2, 53–57
   * on the Free plan). They show "Plano pago" and are not added; choosing one calls `onPaidOnlySelect`.
   */
  paidOnlyTypes?: readonly number[];
  onPaidOnlySelect?: (type: number) => void;
  /** "Ver planos" shown in the Instagram group note when some action is paid only. */
  paidPlanAction?: ReactNode;
}

const SOON_NOTE_ID = 'picker-soon-note';
const PAID_NOTE_ID = 'picker-paid-note';
const ADDED_NOTE_ID = 'picker-added-note';
const RESULTS_ID = 'picker-results';

/**
 * Icon tile. Available actions get the brand/category color; "coming soon" actions are neutral
 * (gray) with a gray padlock — only active actions are colored (docs/design/entry-picker-redesign.md).
 */
const ActionTile = ({ action, available, added = false }: { action: EntryActionDefinition; available: boolean; added?: boolean }) => (
  <span
    aria-hidden="true"
    className={cn(
      'relative grid size-12 shrink-0 place-items-center rounded-md text-xl ring-1 ring-inset ring-foreground/10',
      !available && 'bg-muted text-muted-foreground',
    )}
    style={available ? entryActionTileStyle(action) : undefined}
  >
    <FontAwesomeIcon icon={action.icon} />
    {available && action.category === 'instagram' && <InstagramBadge />}
    {!available && (
      <span className="absolute -bottom-1 -right-1 grid size-5 place-items-center rounded-full border border-border bg-surface text-[0.625rem] text-muted-foreground shadow-sm">
        <FontAwesomeIcon icon={added ? faCheck : faLock} />
      </span>
    )}
  </span>
);

/** "Escolher ação" modal: the entry action catalog, colored by brand (docs/design/entry-picker-redesign.md). */
const EntryActionPicker = ({
  open, onOpenChange, onSelect, onCloseAutoFocus, alreadyAddedTypes = [], paidOnlyTypes = [], onPaidOnlySelect,
  paidPlanAction,
}: EntryActionPickerProps) => {
  const { t } = useTranslation();
  const isMobile = useIsMobile();
  const firstAvailableRef = useRef<HTMLButtonElement>(null);
  const [query, setQuery] = useState('');

  const actionName = (action: EntryActionDefinition): string => t(`entryActions.${action.key}.name`);

  const term = normalize(query.trim());

  // Filter by translated name or category (accent-insensitive: "Instagram" finds the 7 Instagram
  // actions), then group by category; within a group: available first, then alphabetical by name.
  const groups = useMemo(() => {
    const matching = term === ''
      ? ENTRY_ACTION_CATALOG
      : ENTRY_ACTION_CATALOG.filter((action) => normalize(t(`entryActions.${action.key}.name`)).includes(term)
        || (action.category === 'instagram' && normalize(t('entryActions.categories.instagram')).includes(term)));
    return groupByCategory(matching).map((group) => ({
      ...group,
      actions: [...group.actions].sort((a, b) =>
        Number(b.available) - Number(a.available)
        || t(`entryActions.${a.key}.name`).localeCompare(t(`entryActions.${b.key}.name`))),
    }));
  }, [t, term]);

  const totalResults = groups.reduce((sum, group) => sum + group.actions.length, 0);
  const added = new Set(alreadyAddedTypes);
  const paidOnly = new Set(paidOnlyTypes);
  const firstAvailableType = groups.flatMap((group) => group.actions)
    .find((action) => action.available && !added.has(action.type) && !paidOnly.has(action.type))?.type;

  // Reset the search each time the picker opens; focus starts on the available action (not the search).
  useEffect(() => {
    if (!open) return undefined;
    setQuery('');
    const frame = window.requestAnimationFrame(() => {
      firstAvailableRef.current?.scrollIntoView?.({ block: 'center' });
    });
    return () => window.cancelAnimationFrame(frame);
  }, [open]);

  const choose = (action: EntryActionDefinition) => {
    if (!action.available || added.has(action.type) || paidOnly.has(action.type)) return;
    onSelect(action.type);
    onOpenChange(false);
  };

  return (
    <Modal
      open={open}
      onOpenChange={onOpenChange}
      size={isMobile ? 'full' : 'xl'}
      title={t('campaignBuilder.entries.picker.title')}
      description={t('campaignBuilder.entries.picker.description')}
      closeLabel={t('shared.close')}
      initialFocus={firstAvailableRef}
      onCloseAutoFocus={onCloseAutoFocus}
      footer={isMobile ? undefined : (
        <ModalClose asChild>
          <Button variant="outline">{t('shared.cancel')}</Button>
        </ModalClose>
      )}
    >
      <div className="sticky top-0 z-10 -mx-1 mb-2 bg-surface px-1 pb-3 pt-1">
        <Input
          id="picker-search"
          variant="search"
          label={t('campaignBuilder.entries.picker.searchLabel')}
          placeholder={t('campaignBuilder.entries.picker.searchPlaceholder')}
          autoComplete="off"
          aria-controls={RESULTS_ID}
          value={query}
          onChange={(event) => setQuery(event.target.value)}
        />
      </div>

      <p className="sr-only" aria-live="polite">
        {term !== '' && t('campaignBuilder.entries.picker.resultsCount', { count: totalResults })}
      </p>

      <div id={RESULTS_ID}>
        {totalResults === 0 ? (
          <div className="flex flex-col items-center gap-2 py-8 text-center text-muted-foreground">
            <FontAwesomeIcon icon={faMagnifyingGlass} className="text-2xl" aria-hidden="true" />
            <p className="text-sm">{t('campaignBuilder.entries.picker.noResults', { term: query.trim() })}</p>
            <Button variant="ghost" size="sm" onClick={() => setQuery('')}>
              {t('campaignBuilder.entries.picker.clearSearch')}
            </Button>
          </div>
        ) : (
          <div className="flex flex-col gap-6">
            {groups.map((group) => (
              <section key={group.category} aria-labelledby={`cat-${group.category}`}>
                <h3
                  id={`cat-${group.category}`}
                  className="mb-3 flex items-center gap-2 font-sans text-sm font-semibold uppercase tracking-wide text-muted-foreground"
                >
                  <FontAwesomeIcon icon={CATEGORY_ICONS[group.category]} aria-hidden="true" />
                  <span>
                    {t(`entryActions.categories.${group.category}`)}
                    <span className="tabular-nums"> · {group.actions.length}</span>
                  </span>
                </h3>
                {group.category === 'instagram' && group.actions.some((action) => paidOnly.has(action.type)) && (
                  <Alert
                    variant="info"
                    className="mb-3"
                    action={paidPlanAction}
                  >
                    {t('campaignBuilder.entries.picker.paidPlanNote')}
                  </Alert>
                )}
                <ul role="list" className="grid grid-cols-2 gap-2 sm:grid-cols-3">
                  {group.actions.map((action) => (
                    <li key={action.type}>
                      {action.available && paidOnly.has(action.type) ? (
                        // Feature 017 (pricing.md §5.5): not in the plan — normal contrast, "Plano pago".
                        <button
                          type="button"
                          aria-disabled="true"
                          aria-describedby={PAID_NOTE_ID}
                          onClick={() => { onPaidOnlySelect?.(action.type); }}
                          className={cn(
                            'flex min-h-16 w-full cursor-not-allowed items-center gap-3 rounded-md border border-border bg-surface-2 p-3 text-left',
                            focusRing,
                          )}
                        >
                          <ActionTile action={action} available />
                          <span className="flex min-w-0 flex-col items-start gap-1">
                            <span className="break-words text-sm font-semibold text-foreground">{actionName(action)}</span>
                            <Badge variant="info" icon={<FontAwesomeIcon icon={faLock} />}>
                              {t('campaignBuilder.entries.picker.paidPlan')}
                            </Badge>
                          </span>
                        </button>
                      ) : action.available && added.has(action.type) ? (
                        <button
                          type="button"
                          aria-disabled="true"
                          aria-describedby={`${ADDED_NOTE_ID}-${action.type}`}
                          onClick={() => choose(action)}
                          className={cn(
                            'flex min-h-16 w-full cursor-default items-center gap-3 rounded-md border border-border bg-surface p-3 text-left',
                            focusRing,
                          )}
                        >
                          <ActionTile action={action} available={false} added />
                          <span className="flex min-w-0 flex-col items-start gap-1">
                            <span className="break-words text-sm font-semibold text-muted-foreground">{actionName(action)}</span>
                            <Badge variant="neutral" icon={<FontAwesomeIcon icon={faCircleCheck} />}>
                              {t('campaignBuilder.entries.picker.alreadyAdded')}
                            </Badge>
                          </span>
                        </button>
                      ) : action.available ? (
                        <button
                          type="button"
                          ref={action.type === firstAvailableType ? firstAvailableRef : undefined}
                          onClick={() => choose(action)}
                          className={cn(
                            'flex min-h-16 w-full cursor-pointer items-center gap-3 rounded-md border-2 border-foreground bg-surface p-3 text-left shadow-pop-sm',
                            'transition-colors duration-150 motion-safe:hover:bg-primary-subtle',
                            focusRing,
                          )}
                        >
                          <ActionTile action={action} available />
                          <span className="min-w-0 break-words text-sm font-semibold text-foreground">{actionName(action)}</span>
                        </button>
                      ) : (
                        <button
                          type="button"
                          aria-disabled="true"
                          aria-describedby={SOON_NOTE_ID}
                          title={t('campaignBuilder.entries.picker.soon')}
                          onClick={() => choose(action)}
                          className={cn(
                            'flex min-h-16 w-full cursor-default items-center gap-3 rounded-md border border-border bg-surface p-3 text-left',
                            focusRing,
                          )}
                        >
                          <ActionTile action={action} available={false} />
                          <span className="min-w-0 break-words text-sm font-semibold text-muted-foreground">{actionName(action)}</span>
                        </button>
                      )}
                    </li>
                  ))}
                </ul>
              </section>
            ))}
          </div>
        )}
      </div>
      <p id={SOON_NOTE_ID} className="sr-only">{t('campaignBuilder.entries.picker.soonNote')}</p>
      <p id={PAID_NOTE_ID} className="sr-only">{t('campaignBuilder.entries.picker.paidPlanNote')}</p>
      {/* One note per single-per-campaign type (referral, confirm e-mail, e-mail invite; §11.4). */}
      {[...added].map((type) => (
        <p key={type} id={`${ADDED_NOTE_ID}-${type}`} className="sr-only">
          {t(`campaignBuilder.entries.picker.alreadyAddedNotes.${type}`, {
            defaultValue: t('campaignBuilder.entries.picker.alreadyAddedNote'),
          })}
        </p>
      ))}
    </Modal>
  );
};

export default EntryActionPicker;
