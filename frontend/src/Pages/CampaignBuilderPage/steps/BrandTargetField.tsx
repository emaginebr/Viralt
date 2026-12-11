import type { ReactNode } from 'react';
import type { TFunction } from 'i18next';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faGlobe, faLink, faPlus, faRotateRight } from '@fortawesome/free-solid-svg-icons';
import { Alert, Button, Radio, RadioGroup, describedBy } from '../../../Components/ui';
import BrandNetworkTile, { brandNetworkName } from '../../../Components/BrandNetworkTile';
import {
  brandTargetMode, entryTypeBrandNetwork, usesBrandProfile, type BrandTargetMode,
} from '../../../Services/entryActionCatalog';
import {
  brandExtraLinks, brandPageHref, brandProfileUrl, brandSiteHost, brandTargetUrl, type EntryBrandState,
} from '../../../Services/brandTarget';
import { BRAND_NETWORK_LINK } from '../../../types/brand';
import type { EntryMethodFormItem } from '../../../types/campaignEntry';
import type { EntryMethodField } from '../../../Services/entryMethodValidation';
import NewTabLink from './NewTabLink';

const P = 'campaignBuilder.entries.target';

/** Translated name of the brand network of a task ("Instagram"), or ''. */
export const entryNetworkName = (t: TFunction, entryType: number, state: EntryBrandState | undefined): string => {
  const networks = state?.networks ?? [];
  const network = entryTypeBrandNetwork(entryType, networks);
  if (network === null) return '';
  return brandNetworkName(t, network, networks.find((item) => item.network === network)?.name);
};

/** Hint of the "Link de conteúdo" input: where the link must come from (brands.md §9.2/§9.4). */
export const contentLinkHint = (t: TFunction, item: EntryMethodFormItem, state: EntryBrandState): string | null => {
  const brand = state.brand;
  if (!brand) return null;
  const mode = brandTargetMode(item.entryType, state.networks);
  const host = brandSiteHost(brand) ?? '—';
  if (mode === 'site') return t(`${P}.hintSite`, { host });
  if (mode === 'siteOrLink') return t(`${P}.hintNoNetwork`, { host });
  const network = entryTypeBrandNetwork(item.entryType, state.networks);
  const profile = brandProfileUrl(brand, network);
  if (mode === 'instagramPost') return profile ? t(`${P}.instagramPostHint`, { profile }) : null;
  if (mode !== 'network' || !profile) return null;
  const info = state.networks.find((entry) => entry.network === network);
  if (info?.contentUrlHasProfile) return t(`${P}.hintProfilePrefix`, { profile });
  const domains = info && info.domains.length > 0 ? info.domains.join(', ') : '';
  return domains
    ? t(`${P}.hintNetworkDomain`, { domains, network: entryNetworkName(t, item.entryType, state) })
    : null;
};

/** "Atualizar" (reloads the brand after editing it in another tab). */
const RefreshButton = ({ state }: { state: EntryBrandState }) => {
  const { t } = useTranslation();
  if (!state.onRefresh) return null;
  return (
    <Button
      variant="ghost"
      size="sm"
      loading={state.refreshing}
      leftIcon={<FontAwesomeIcon icon={faRotateRight} aria-hidden="true" />}
      onClick={state.onRefresh}
    >
      {t(`${P}.refresh`)}
    </Button>
  );
};

/**
 * "A marca {marca} não tem perfil de {Rede}." with the shortcut to add it in a new tab
 * (`/brands/{id}?from=builder&add={network}`) and "Atualizar" (brands.md §9.2). `network` null =
 * the brand website (type 1); `links` = site and extra links (group E).
 */
export const BrandMissingAlert = ({
  id, state, network, links = false, networkName,
}: { id?: string; state: EntryBrandState; network: number | null; links?: boolean; networkName: string }) => {
  const { t } = useTranslation();
  const brand = state.brand;
  if (!brand) return null;
  const isSite = network === null;
  const title = links
    ? t(`${P}.noSiteNoLinks`, { brand: brand.name })
    : isSite ? t(`${P}.missingSite`, { brand: brand.name }) : t(`${P}.missingProfile`, { brand: brand.name, network: networkName });
  const cta = links ? t(`${P}.addLink`) : isSite ? t(`${P}.addSite`) : t(`${P}.addProfile`, { network: networkName });
  const add = links ? BRAND_NETWORK_LINK : isSite ? null : network;
  return (
    <Alert id={id} variant="warning" title={title}>
      {!links && <p>{t(`${P}.missingProfileText`)}</p>}
      <div className="mt-2 flex flex-wrap items-center gap-2">
        <NewTabLink
          href={brandPageHref(brand.brandId, add)}
          variant="outline"
          icon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}
        >
          {cta}
        </NewTabLink>
        <RefreshButton state={state} />
      </div>
    </Alert>
  );
};

/** Read-only line with the URL the task will use (brands.md §9.2). */
const ResolvedLine = ({ id, url, network }: { id: string; url: string; network: number | null }) => {
  const { t } = useTranslation();
  return (
    <div id={id} className="flex min-w-0 flex-col gap-1">
      <div className="flex min-w-0 items-center gap-2 rounded-md border border-border bg-surface-2 px-3 py-1">
        {network !== null ? (
          <BrandNetworkTile network={network} size="sm" />
        ) : (
          <span aria-hidden="true" className="grid size-7 shrink-0 place-items-center rounded-md bg-muted text-sm text-muted-foreground">
            <FontAwesomeIcon icon={faGlobe} />
          </span>
        )}
        <span className="min-w-0 flex-1 truncate font-mono text-sm text-foreground" title={url}>{url}</span>
        <NewTabLink href={url} className="ml-auto shrink-0">{t(`${P}.open`)}</NewTabLink>
      </div>
      <p className="text-sm text-muted-foreground">{t(`${P}.resolvedNote`)}</p>
    </div>
  );
};

export interface BrandTargetFieldProps {
  item: EntryMethodFormItem;
  state: EntryBrandState;
  fieldId: (field: EntryMethodField) => string;
  errorText: (field: EntryMethodField) => string | undefined;
  update: (patch: Partial<EntryMethodFormItem>) => void;
  /** The "Link de conteúdo" input (same control as before), with the brand rule as hint. */
  renderContentInput: (hint: string | null) => ReactNode;
}

/**
 * Target of a task with a brand (feature 014, brands.md §9): "Perfil da marca"/"Site da marca" ×
 * "Link de conteúdo" for the network types and type 1 (groups A, B), only the content link for the
 * types without a network (group E) and the fixed brand profile of the Instagram 2/52 (group C).
 */
const BrandTargetField = ({ item, state, fieldId, errorText, update, renderContentInput }: BrandTargetFieldProps) => {
  const { t } = useTranslation();
  const mode: BrandTargetMode | null = brandTargetMode(item.entryType, state.networks);
  const brand = state.brand;
  const network = entryTypeBrandNetwork(item.entryType, state.networks);
  const networkName = entryNetworkName(t, item.entryType, state);
  const urlId = fieldId('targetUrl');
  const base = urlId.replace(/-url$/, '');
  const missingId = `${base}-brand-missing`;
  const resolvedId = `${base}-brand-resolved`;
  const error = errorText('targetUrl');
  const hint = contentLinkHint(t, item, state);

  if (!mode) return <>{renderContentInput(null)}</>;

  // --- Group E: only a content link of the site or an extra link ---
  if (mode === 'siteOrLink') {
    const noLinks = !!brand && !brand.websiteUrl?.trim() && brandExtraLinks(brand).length === 0;
    return (
      <>
        {renderContentInput(hint)}
        {noLinks && <BrandMissingAlert state={state} network={null} links networkName="" />}
      </>
    );
  }

  const resolved = brandTargetUrl(item.entryType, brand, state.networks);
  const lineNetwork = mode === 'site' ? null : network;
  const resolvedArea = !brand ? (
    <p className="text-sm text-muted-foreground">{t('campaignBuilder.entries.noBrand')}</p>
  ) : resolved ? (
    <ResolvedLine id={resolvedId} url={resolved} network={lineNetwork} />
  ) : (
    <BrandMissingAlert id={missingId} state={state} network={mode === 'site' ? null : network} networkName={networkName} />
  );

  // --- Group C: Instagram 2/52, always the brand profile ---
  if (mode === 'forcedProfile') {
    return (
      <div
        id={urlId}
        tabIndex={-1}
        className="flex min-w-0 flex-col gap-2 rounded-sm focus:outline-none"
        aria-describedby={describedBy(resolved ? resolvedId : missingId)}
      >
        <p className="text-sm font-semibold text-foreground">{t('campaignBuilder.entries.fields.igProfile')}</p>
        <p className="-mt-1 text-sm text-muted-foreground">{t(`${P}.instagramAlways`)}</p>
        {resolvedArea}
        {error && <p className="text-sm font-medium text-danger">{error}</p>}
      </div>
    );
  }

  // --- Groups A and B: profile/site × content link ---
  const byBrand = usesBrandProfile(item, state.networks);
  const isSite = mode === 'site';
  const profileMissing = !!brand && mode === 'network' && !brandProfileUrl(brand, network);
  return (
    <>
      <RadioGroup legend={t(`${P}.legend`)} error={byBrand ? error : undefined}>
        <div className="grid gap-2 @md/form:grid-cols-2 [&>*]:min-w-0">
          <Radio
            id={byBrand ? urlId : `${base}-target-brand`}
            name={`${base}-target`}
            variant="card"
            checked={byBrand}
            onChange={() => update({ useBrandProfile: true })}
            aria-describedby={byBrand ? (resolved ? resolvedId : missingId) : undefined}
            icon={isSite || network === null
              ? <FontAwesomeIcon icon={faGlobe} />
              : <BrandNetworkTile network={network} />}
            label={t(isSite ? `${P}.brandSite` : `${P}.brandProfile`)}
            description={isSite ? t(`${P}.brandSiteDesc`) : t(`${P}.brandProfileDesc`, { network: networkName })}
          />
          <Radio
            id={`${base}-target-content`}
            name={`${base}-target`}
            variant="card"
            checked={!byBrand}
            onChange={() => update({ useBrandProfile: false })}
            icon={<FontAwesomeIcon icon={faLink} />}
            label={t(`${P}.contentLink`)}
            description={t(`${P}.contentLinkDesc`)}
          />
        </div>
      </RadioGroup>
      {byBrand ? resolvedArea : (
        <>
          {renderContentInput(hint)}
          {profileMissing && <BrandMissingAlert state={state} network={network} networkName={networkName} />}
        </>
      )}
    </>
  );
};

export default BrandTargetField;
