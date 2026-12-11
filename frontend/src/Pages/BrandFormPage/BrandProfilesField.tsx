import { useRef, type ReactNode, type RefObject } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faChevronDown, faPlus, faTrashCan } from '@fortawesome/free-solid-svg-icons';
import { Button, DropdownMenu, Input, type DropdownMenuItem } from '../../Components/ui';
import { BrandNetworkTile, brandNetworkName } from '../../Components/BrandNetworkTile';
import { getBrandNetworkVisual, socialNetworks } from '../../Services/brandNetworkCatalog';
import type { BrandNetworkInfo } from '../../types/brand';
import { profileFieldId, type BrandFormErrors, type ProfileRow } from './formModel';

export interface BrandProfilesFieldProps {
  rows: ProfileRow[];
  catalog: BrandNetworkInfo[];
  errors: BrandFormErrors;
  onChangeUrl: (rowId: string, url: string) => void;
  onBlurUrl: (rowId: string) => void;
  onAdd: (network: number) => void;
  onRemove: (rowId: string) => void;
  /** "Adicionar perfil" (focus target when the last row is removed). */
  addButtonRef: RefObject<HTMLButtonElement>;
  disabled?: boolean;
}

/** Social profiles of the brand, one per network (docs/design/brands.md §5.4). */
const BrandProfilesField = ({
  rows, catalog, errors, onChangeUrl, onBlurUrl, onAdd, onRemove, addButtonRef, disabled = false,
}: BrandProfilesFieldProps) => {
  const { t } = useTranslation();
  /** A network was chosen: the focus goes to its new field, not back to the menu trigger. */
  const choseRef = useRef<boolean>(false);
  const all = socialNetworks(catalog);
  const used = new Set(rows.map((row) => row.network));
  const available = all.filter((item) => !used.has(item.network));
  const nameOf = (network: number): string =>
    brandNetworkName(t, network, catalog.find((item) => item.network === network)?.name);

  const items: DropdownMenuItem[] = available.map((item) => ({
    label: nameOf(item.network),
    icon: <BrandNetworkTile network={item.network} size="sm" />,
    onSelect: () => {
      choseRef.current = true;
      onAdd(item.network);
    },
  }));

  let content: ReactNode;
  if (rows.length === 0) {
    content = <p className="text-sm text-muted-foreground">{t('brands.form.profiles.none')}</p>;
  } else {
    content = (
      <ul className="flex flex-col gap-3">
        {rows.map((row) => {
          const name = nameOf(row.network);
          const id = profileFieldId(row.rowId);
          return (
            <li key={row.rowId} className="flex items-start gap-3">
              <BrandNetworkTile network={row.network} className="mt-7" />
              <Input
                id={id}
                label={name}
                type="url"
                inputMode="url"
                autoComplete="url"
                value={row.url}
                placeholder={getBrandNetworkVisual(row.network).placeholder}
                error={errors[id]}
                onChange={(event) => onChangeUrl(row.rowId, event.target.value)}
                onBlur={() => onBlurUrl(row.rowId)}
                className="font-mono"
                wrapperClassName="min-w-0 flex-1"
              />
              <Button
                variant="ghost"
                size="icon"
                className="mt-6"
                disabled={disabled}
                aria-label={t('brands.form.profiles.remove', { network: name })}
                onClick={() => onRemove(row.rowId)}
              >
                <FontAwesomeIcon icon={faTrashCan} aria-hidden="true" />
              </Button>
            </li>
          );
        })}
      </ul>
    );
  }

  return (
    <div className="flex flex-col gap-4">
      {content}
      <div className="flex flex-wrap items-center justify-between gap-2">
        {available.length > 0 ? (
          <DropdownMenu
            align="start"
            className="max-h-80 overflow-y-auto"
            items={items}
            onCloseAutoFocus={(event) => {
              if (!choseRef.current) return;
              choseRef.current = false;
              event.preventDefault();
            }}
            trigger={(
              <Button
                ref={addButtonRef}
                variant="outline"
                size="sm"
                disabled={disabled}
                leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}
                rightIcon={<FontAwesomeIcon icon={faChevronDown} className="text-xs" aria-hidden="true" />}
              >
                {t('brands.form.profiles.add')}
              </Button>
            )}
          />
        ) : (
          <p className="text-sm text-muted-foreground">{t('brands.form.profiles.allAdded')}</p>
        )}
        <p className="text-xs tabular-nums text-muted-foreground">
          {t('brands.form.profiles.count', { count: rows.length, total: all.length })}
        </p>
      </div>
    </div>
  );
};

export default BrandProfilesField;
