import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import BrandLogoFrame from '../../Components/BrandLogoFrame';
import { Button, Checkbox, textLinkClasses } from '../../Components/ui';
import type { TeamBrand } from '../../types/team';

export interface BrandPermissionMatrixProps {
  /** Member whose permissions are edited (legend and accessible names). */
  memberName: string;
  memberUserId: number;
  brands: TeamBrand[];
  /** Brands currently checked (draft). */
  selected: number[];
  dirty: boolean;
  saving: boolean;
  onChange: (next: number[]) => void;
  onSave: () => void;
  onCancel: () => void;
}

/**
 * Brand × "Pode editar" matrix of one member (docs/design/teams.md §2.5): a fieldset with one card
 * checkbox per brand of the owner, a tri-state "Selecionar todas" and "Salvar permissões" (enabled
 * only with a change). Unchecked = read only.
 */
const BrandPermissionMatrix = ({
  memberName, memberUserId, brands, selected, dirty, saving, onChange, onSave, onCancel,
}: BrandPermissionMatrixProps) => {
  const { t } = useTranslation();

  if (brands.length === 0) {
    return (
      <p className="text-sm text-muted-foreground">
        {t('team.members.noBrands')}{' '}
        <Link to="/brands/new" className={textLinkClasses}>{t('team.members.createBrand')}</Link>
      </p>
    );
  }

  const checked = new Set(selected);
  const allChecked = brands.every((brand) => checked.has(brand.brandId));
  const someChecked = !allChecked && brands.some((brand) => checked.has(brand.brandId));

  const toggle = (brandId: number): void => {
    onChange(checked.has(brandId) ? selected.filter((id) => id !== brandId) : [...selected, brandId]);
  };

  const noChangesId = `team-perm-nochange-${memberUserId}`;

  return (
    <fieldset className="flex flex-col gap-3">
      <legend className="mb-2 text-sm font-semibold">{t('team.members.matrixLegend', { name: memberName })}</legend>
      <Checkbox
        id={`team-perm-all-${memberUserId}`}
        label={t('team.members.selectAll')}
        checked={allChecked}
        indeterminate={someChecked}
        aria-checked={someChecked ? 'mixed' : allChecked}
        onChange={() => { onChange(allChecked ? [] : brands.map((brand) => brand.brandId)); }}
      />
      <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
        {brands.map((brand) => (
          <Checkbox
            key={brand.brandId}
            id={`team-perm-${memberUserId}-${brand.brandId}`}
            variant="card"
            checked={checked.has(brand.brandId)}
            onChange={() => { toggle(brand.brandId); }}
            aria-label={t('team.members.canEditLabel', { brand: brand.name })}
            label={
              <span className="flex items-center gap-3">
                <BrandLogoFrame src={brand.logoImageUrl} name={brand.name} size="sm" />
                <span className="flex min-w-0 flex-col">
                  <span className="break-words font-medium">{brand.name}</span>
                  <span className="text-sm text-muted-foreground">{t('team.members.canEdit')}</span>
                </span>
              </span>
            }
          />
        ))}
      </div>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <p className="text-sm text-muted-foreground">{t('team.members.readHint')}</p>
        <div className="flex flex-wrap gap-2">
          <Button variant="outline" size="sm" onClick={onCancel} disabled={saving}>
            {t('team.members.cancel')}
          </Button>
          <Button
            variant="primary"
            size="sm"
            disabled={!dirty}
            loading={saving}
            loadingText={t('team.members.saving')}
            aria-describedby={dirty ? undefined : noChangesId}
            onClick={onSave}
          >
            {t('team.members.save')}
          </Button>
          {!dirty && <span id={noChangesId} className="sr-only">{t('team.members.noChanges')}</span>}
        </div>
      </div>
    </fieldset>
  );
};

export default BrandPermissionMatrix;
