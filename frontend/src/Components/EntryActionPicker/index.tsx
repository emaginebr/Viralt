import { useEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faCartShopping, faClock, faHandPointer, faShapes, faShareNodes, type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { Badge, Button, Modal, ModalClose, cn, focusRing } from '../ui';
import { groupByCategory } from '../../Services/entryActionCatalog';
import type { EntryActionCategory, EntryActionDefinition } from '../../types/entryAction';

const CATEGORY_ICONS: Record<EntryActionCategory, IconDefinition> = {
  social: faShareNodes,
  engagement: faHandPointer,
  purchase: faCartShopping,
  other: faShapes,
};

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
}

const SOON_NOTE_ID = 'picker-soon-note';

/** "Escolher ação" modal: the entry action catalog grouped by category (docs/design/entry-methods.md §2). */
const EntryActionPicker = ({ open, onOpenChange, onSelect, onCloseAutoFocus }: EntryActionPickerProps) => {
  const { t } = useTranslation();
  const isMobile = useIsMobile();
  const firstAvailableRef = useRef<HTMLButtonElement>(null);

  const actionName = (action: EntryActionDefinition): string => t(`entryActions.${action.key}.name`);

  // Within a category: available first, then alphabetical by translated name.
  const groups = useMemo(
    () => groupByCategory().map((group) => ({
      ...group,
      actions: [...group.actions].sort((a, b) =>
        Number(b.available) - Number(a.available)
        || t(`entryActions.${a.key}.name`).localeCompare(t(`entryActions.${b.key}.name`))),
    })),
    [t],
  );
  const firstAvailableType = groups.flatMap((group) => group.actions).find((action) => action.available)?.type;

  // Initial focus is on the available action; center it so mobile users do not scroll 30 items.
  useEffect(() => {
    if (!open) return undefined;
    const frame = window.requestAnimationFrame(() => {
      firstAvailableRef.current?.scrollIntoView?.({ block: 'center' });
    });
    return () => window.cancelAnimationFrame(frame);
  }, [open]);

  const choose = (action: EntryActionDefinition) => {
    if (!action.available) return;
    onSelect(action.type);
    onOpenChange(false);
  };

  return (
    <Modal
      open={open}
      onOpenChange={onOpenChange}
      size={isMobile ? 'full' : 'lg'}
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
            <ul role="list" className="grid grid-cols-2 gap-2 sm:grid-cols-3">
              {group.actions.map((action) => (
                <li key={action.type}>
                  {action.available ? (
                    <button
                      type="button"
                      ref={action.type === firstAvailableType ? firstAvailableRef : undefined}
                      onClick={() => choose(action)}
                      className={cn(
                        'flex min-h-16 w-full cursor-pointer items-center gap-3 rounded-md border border-input bg-background p-3 text-left',
                        'transition-colors duration-150 hover:border-primary hover:bg-primary-subtle',
                        focusRing,
                      )}
                    >
                      <span aria-hidden="true" className="grid size-10 shrink-0 place-items-center rounded-md bg-accent text-lg text-accent-foreground">
                        <FontAwesomeIcon icon={action.icon} />
                      </span>
                      <span className="min-w-0 break-words text-sm font-semibold">{actionName(action)}</span>
                    </button>
                  ) : (
                    <button
                      type="button"
                      aria-disabled="true"
                      aria-describedby={SOON_NOTE_ID}
                      onClick={() => choose(action)}
                      className={cn(
                        'flex min-h-16 w-full cursor-default items-center gap-3 rounded-md border border-border bg-surface-2 p-3 text-left',
                        focusRing,
                      )}
                    >
                      <span aria-hidden="true" className="grid size-10 shrink-0 place-items-center rounded-md bg-background text-lg text-muted-foreground">
                        <FontAwesomeIcon icon={action.icon} />
                      </span>
                      <span className="flex min-w-0 flex-col gap-1">
                        <span className="break-words text-sm font-semibold text-muted-foreground">{actionName(action)}</span>
                        <Badge variant="neutral" icon={<FontAwesomeIcon icon={faClock} />} className="self-start">
                          {t('campaignBuilder.entries.picker.soon')}
                        </Badge>
                      </span>
                    </button>
                  )}
                </li>
              ))}
            </ul>
          </section>
        ))}
        <p id={SOON_NOTE_ID} className="sr-only">{t('campaignBuilder.entries.picker.soonNote')}</p>
      </div>
    </Modal>
  );
};

export default EntryActionPicker;
