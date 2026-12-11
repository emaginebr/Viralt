import type { RefObject } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faLink, faPlus, faTrashCan } from '@fortawesome/free-solid-svg-icons';
import { Button, Input } from '../../Components/ui';
import { BRAND_LINK_LABEL_MAX, BRAND_MAX_LINKS } from '../../types/brand';
import { linkLabelFieldId, linkUrlFieldId, type BrandFormErrors, type LinkRow } from './formModel';

const LIMIT_NOTE_ID = 'brand-links-limit';

export interface BrandLinksFieldProps {
  rows: LinkRow[];
  errors: BrandFormErrors;
  onChange: (rowId: string, field: 'label' | 'url', value: string) => void;
  onBlur: (rowId: string, field: 'label' | 'url') => void;
  onAdd: () => void;
  onRemove: (rowId: string) => void;
  addButtonRef: RefObject<HTMLButtonElement>;
  max?: number;
  disabled?: boolean;
}

/** Extra links of the brand, with label, up to 10 (docs/design/brands.md §5.5). */
const BrandLinksField = ({
  rows, errors, onChange, onBlur, onAdd, onRemove, addButtonRef, max = BRAND_MAX_LINKS, disabled = false,
}: BrandLinksFieldProps) => {
  const { t } = useTranslation();
  const atLimit = rows.length >= max;

  return (
    <div className="@container flex flex-col gap-4">
      {rows.length > 0 && (
        <ul className="flex flex-col gap-4">
          {rows.map((row, index) => {
            const labelId = linkLabelFieldId(row.rowId);
            const urlId = linkUrlFieldId(row.rowId);
            const removeLabel = row.label.trim()
              ? t('brands.form.links.remove', { label: row.label.trim() })
              : t('brands.form.links.removeNumber', { number: index + 1 });
            return (
              <li
                key={row.rowId}
                className="grid grid-cols-[minmax(0,1fr)_auto] gap-3 @md:grid-cols-[minmax(0,14rem)_minmax(0,1fr)_auto]"
              >
                <Input
                  id={labelId}
                  label={t('brands.form.links.label')}
                  value={row.label}
                  maxLength={BRAND_LINK_LABEL_MAX}
                  placeholder={t('brands.form.links.labelPlaceholder')}
                  error={errors[labelId]}
                  onChange={(event) => onChange(row.rowId, 'label', event.target.value)}
                  onBlur={() => onBlur(row.rowId, 'label')}
                />
                <Input
                  id={urlId}
                  label={t('brands.form.links.url')}
                  type="url"
                  inputMode="url"
                  value={row.url}
                  placeholder="https://apps.apple.com/app/id…"
                  leftIcon={<FontAwesomeIcon icon={faLink} />}
                  error={errors[urlId]}
                  onChange={(event) => onChange(row.rowId, 'url', event.target.value)}
                  onBlur={() => onBlur(row.rowId, 'url')}
                  className="font-mono"
                  wrapperClassName="col-span-2 row-start-2 @md:col-span-1 @md:row-start-1 @md:col-start-2"
                />
                <Button
                  variant="ghost"
                  size="icon"
                  className="col-start-2 row-start-1 mt-6 @md:col-start-3"
                  disabled={disabled}
                  aria-label={removeLabel}
                  onClick={() => onRemove(row.rowId)}
                >
                  <FontAwesomeIcon icon={faTrashCan} aria-hidden="true" />
                </Button>
              </li>
            );
          })}
        </ul>
      )}
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="flex flex-wrap items-center gap-3">
          <Button
            ref={addButtonRef}
            variant="outline"
            size="sm"
            disabled={disabled}
            aria-disabled={atLimit || undefined}
            aria-describedby={atLimit ? LIMIT_NOTE_ID : undefined}
            onClick={() => { if (!atLimit) onAdd(); }}
            leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}
          >
            {t('brands.form.links.add')}
          </Button>
          {atLimit && (
            <p id={LIMIT_NOTE_ID} className="text-sm text-muted-foreground">
              {t('brands.form.links.limit', { max })}
            </p>
          )}
        </div>
        <p className="text-xs tabular-nums text-muted-foreground">
          {t('brands.form.links.count', { count: rows.length, max })}
        </p>
      </div>
    </div>
  );
};

export default BrandLinksField;
