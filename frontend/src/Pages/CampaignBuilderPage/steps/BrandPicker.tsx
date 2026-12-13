import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faBuilding, faGear, faLock, faPen, faPlus, faRotateRight } from '@fortawesome/free-solid-svg-icons';
import { Alert, Badge, Button, Radio, RadioGroup, Skeleton } from '../../../Components/ui';
import BrandLogoFrame from '../../../Components/BrandLogoFrame';
import { brandUrlHost } from '../../../Services/brandNetworkCatalog';
import { brandListHref, brandPageHref } from '../../../Services/brandTarget';
import type { BrandInfo, CampaignBrandInfo } from '../../../types/brand';
import type { BuilderBrandsStatus } from '../useBuilderBrands';
import { useCurrentUserId } from '../../../hooks/useCurrentUserId';
import { groupByOwner } from '../../../types/access';
import NewTabLink from './NewTabLink';

/** Id of the brand group (the "Revisão" pendency and the error focus go to it). */
export const BRAND_PICKER_ID = 'campaign-brand';

/** Profiles the chosen brand lacks for the tasks that use them (brands.md §6.4). */
export interface BrandMissingProfiles {
  /** Names of the networks, already joined ("Instagram e TikTok"). */
  networks: string;
  /** Tasks that use them. */
  count: number;
}

export interface BrandPickerProps {
  brands: BrandInfo[];
  count: number;
  /** Feature 017: brand limit of the plan; null = unlimited. */
  max: number | null;
  status: BuilderBrandsStatus;
  /** Chosen brand id (`null` = none). */
  value: number | null;
  onChange: (brandId: number) => void;
  /** Campaign published / with participants: the brand is fixed (brands.md §6.3). */
  locked: boolean;
  /** Brand shown when locked (from the list or the one the campaign came with). */
  selected: CampaignBrandInfo | null;
  /** "Escolha a marca da campanha." (after leaving the step or reaching the review). */
  showError: boolean;
  refreshing: boolean;
  /** Changes after each manual reload: the live region announces it. */
  refreshedAt: number;
  onRefresh: () => void;
  missing?: BrandMissingProfiles | null;
}

/**
 * Brand selector of the "Básico" step (feature 014, docs/design/brands.md §6): cards with logo,
 * name, site and campaign count; shortcuts to create/manage brands in a new tab and "Atualizar
 * marcas"; empty, loading, failure and locked states.
 */
const BrandPicker = ({
  brands, count, max, status, value, onChange, locked, selected, showError, refreshing, refreshedAt, onRefresh, missing,
}: BrandPickerProps) => {
  const { t } = useTranslation();
  const userId = useCurrentUserId();
  const p = 'campaignBuilder.basic';

  const refreshButton = (
    <Button
      variant="ghost"
      size="sm"
      loading={refreshing}
      leftIcon={<FontAwesomeIcon icon={faRotateRight} aria-hidden="true" />}
      onClick={onRefresh}
    >
      {t(`${p}.brandRefresh`)}
    </Button>
  );

  const liveRegion = (
    <p className="sr-only" role="status" aria-live="polite">
      {refreshedAt > 0 ? t(`${p}.brandRefreshed`) : ''}
    </p>
  );

  // --- Locked (published or with participants) ---
  if (locked && selected) {
    const host = brandUrlHost(selected.websiteUrl);
    return (
      <div id={BRAND_PICKER_ID} className="flex min-w-0 flex-col gap-2" tabIndex={-1}>
        <p className="text-sm font-semibold text-foreground">{t(`${p}.brand`)}</p>
        <div className="flex min-w-0 flex-col gap-3 rounded-md border border-border bg-surface-2 p-3">
          <div className="flex min-w-0 items-center gap-3">
            <BrandLogoFrame src={selected.logoImageUrl} name={selected.name} size="sm" />
            <div className="min-w-0 flex-1">
              <p className="flex flex-wrap items-center gap-2">
                <span className="truncate font-semibold text-foreground">{selected.name}</span>
                <Badge variant="neutral" icon={<FontAwesomeIcon icon={faLock} />}>{t(`${p}.brandFixed`)}</Badge>
              </p>
              {host && <p className="truncate text-sm text-muted-foreground">{host}</p>}
            </div>
          </div>
          <p className="text-sm text-muted-foreground">{t(`${p}.brandLocked`)}</p>
          <NewTabLink
            href={brandPageHref(selected.brandId)}
            icon={<FontAwesomeIcon icon={faPen} aria-hidden="true" />}
            className="self-start"
          >
            {t(`${p}.brandEdit`)}
          </NewTabLink>
        </div>
      </div>
    );
  }

  // --- Loading ---
  if (status === 'loading' && brands.length === 0) {
    return (
      <div id={BRAND_PICKER_ID} className="flex min-w-0 flex-col gap-2" aria-busy="true" tabIndex={-1}>
        <p className="text-sm font-semibold text-foreground">{t(`${p}.brand`)}</p>
        <div className="grid gap-2 @xl/form:grid-cols-2">
          <Skeleton className="h-16" />
          <Skeleton className="h-16" />
        </div>
      </div>
    );
  }

  // --- Failure ---
  if (status === 'error' && brands.length === 0) {
    return (
      <div id={BRAND_PICKER_ID} className="flex min-w-0 flex-col gap-2" tabIndex={-1}>
        <p className="text-sm font-semibold text-foreground">{t(`${p}.brand`)}</p>
        <Alert
          variant="danger"
          action={(
            <Button variant="outline" size="sm" loading={refreshing} onClick={onRefresh}>
              {t('brands.retry')}
            </Button>
          )}
        >
          {t(`${p}.brandLoadFailed`)}
        </Alert>
      </div>
    );
  }

  // --- No brands ---
  if (brands.length === 0) {
    return (
      <div id={BRAND_PICKER_ID} className="flex min-w-0 flex-col gap-2" tabIndex={-1}>
        <p className="text-sm font-semibold text-foreground">{t(`${p}.brand`)}</p>
        <div className="flex flex-col items-start gap-3 rounded-md border border-dashed border-input bg-surface-2 p-4">
          <span aria-hidden="true" className="grid size-10 place-items-center rounded-full bg-muted text-muted-foreground">
            <FontAwesomeIcon icon={faBuilding} />
          </span>
          <p className="font-display text-base font-bold text-foreground">{t(`${p}.noBrands.title`)}</p>
          <p className="text-sm text-muted-foreground">{t(`${p}.noBrands.text`)}</p>
          <div className="flex flex-wrap items-center gap-2">
            <NewTabLink
              href={brandPageHref(null)}
              variant="primary"
              icon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}
            >
              {t(`${p}.noBrands.cta`)}
            </NewTabLink>
            {refreshButton}
          </div>
          {/* Feature 016: a team member can also get write permission on a team brand. */}
          <p className="text-sm text-muted-foreground">{t(`${p}.askPermission`)}</p>
          {showError && <p className="text-sm font-medium text-danger">{t(`${p}.brandRequired`)}</p>}
        </div>
        {liveRegion}
      </div>
    );
  }

  // --- Cards ---
  const renderCards = (items: BrandInfo[]) => (
    <div className="grid gap-2 @xl/form:grid-cols-2 [&>*]:min-w-0">
      {items.map((brand) => {
        const host = brandUrlHost(brand.websiteUrl);
        const campaigns = t('brands.campaignCount', { count: brand.campaignCount });
        return (
          <Radio
            key={brand.brandId}
            name="campaignBrand"
            variant="card"
            value={brand.brandId}
            checked={value === brand.brandId}
            onChange={() => onChange(brand.brandId)}
            icon={<BrandLogoFrame src={brand.logoImageUrl} name={brand.name} size="sm" />}
            label={<span className="block truncate">{brand.name}</span>}
            description={<span className="block truncate">{host ? `${host} · ${campaigns}` : campaigns}</span>}
          />
        );
      })}
    </div>
  );

  // Feature 016 (teams.md §6.5): own brands first, then one group per team owner (brands with
  // write permission only; the caller already left the read-only ones out).
  const { own, teams } = groupByOwner(brands, userId);
  const chosenTeam = teams.find((group) => group.items.some((brand) => brand.brandId === value)) ?? null;

  return (
    <div id={BRAND_PICKER_ID} className="flex min-w-0 flex-col gap-2" tabIndex={-1}>
      <RadioGroup legend={t(`${p}.brand`)} error={showError && !value ? t(`${p}.brandRequired`) : undefined}>
        <p className="-mt-1 text-sm text-muted-foreground">{t(`${p}.brandHint`)}</p>
        {teams.length === 0 ? renderCards(own) : (
          <div className="flex flex-col gap-4">
            {own.length > 0 && (
              <div role="group" aria-labelledby="campaign-brand-own" className="flex flex-col gap-2">
                <p id="campaign-brand-own" className="text-sm font-semibold text-foreground">{t(`${p}.ownBrands`)}</p>
                {renderCards(own)}
              </div>
            )}
            {teams.map((group) => {
              const labelId = `campaign-brand-team-${group.owner.userId}`;
              return (
                <div key={group.owner.userId} role="group" aria-labelledby={labelId} className="flex flex-col gap-2">
                  <p id={labelId} className="text-sm font-semibold text-foreground">
                    {t('access.teamOf', { name: group.owner.name })}
                  </p>
                  {renderCards(group.items)}
                </div>
              );
            })}
          </div>
        )}
      </RadioGroup>
      {chosenTeam && (
        <p className="text-sm text-muted-foreground" data-testid="team-brand-hint">
          {t(`${p}.teamBrandHint`, { owner: chosenTeam.owner.name })}
        </p>
      )}
      <div className="flex flex-wrap items-center gap-x-4 gap-y-1">
        {(max === null || count < max) && (
          <NewTabLink href={brandPageHref(null)} icon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}>
            {t(`${p}.brandNew`)}
          </NewTabLink>
        )}
        <NewTabLink href={brandListHref()} icon={<FontAwesomeIcon icon={faGear} aria-hidden="true" />}>
          {t(`${p}.brandManage`)}
        </NewTabLink>
        {refreshButton}
      </div>
      {missing && selected && (
        <Alert variant="warning">
          {t(`${p}.brandSwitchMissing`, { brand: selected.name, networks: missing.networks, count: missing.count })}
        </Alert>
      )}
      {liveRegion}
    </div>
  );
};

export default BrandPicker;
