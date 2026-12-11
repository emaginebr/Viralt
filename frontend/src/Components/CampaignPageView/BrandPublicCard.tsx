import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faArrowUpRightFromSquare, faEnvelope, faGlobe, faLink } from '@fortawesome/free-solid-svg-icons';
import { cn, focusRing, textLinkClasses } from '../ui';
import BrandLogoFrame from '../BrandLogoFrame';
import { brandNetworkName } from '../BrandNetworkTile';
import { brandUrlHost, getBrandNetworkVisual } from '../../Services/brandNetworkCatalog';
import { brandExtraLinks, brandSocialProfiles, hasBrandPublicDetails } from '../../Services/brandTarget';
import type { CampaignBrandInfo } from '../../types/brand';
import { BOLD_MARK, withBoldValue } from '../EmailConfirmationBanner';

export interface BrandPublicCardProps {
  brand: CampaignBrandInfo | null | undefined;
  /** `page`: side card "Quem promove" (§10.2); `widget`: strip before the footer (§10.3). */
  variant?: 'page' | 'widget';
  /** Prefix of the element ids (several pages may be on screen, e.g. the builder preview). */
  idPrefix?: string;
  className?: string;
}

/** Link opened in a new tab, with "(abre em nova aba)" for screen readers. */
const ExternalLink = ({ href, icon, children }: { href: string; icon: typeof faGlobe; children: string }) => {
  const { t } = useTranslation();
  return (
    <a href={href} target="_blank" rel="noopener noreferrer" className={cn(textLinkClasses, 'min-w-0 gap-2 text-sm')}>
      <FontAwesomeIcon icon={icon} className="text-muted-foreground" aria-hidden="true" />
      <span className="min-w-0 truncate">{children}</span>
      <FontAwesomeIcon icon={faArrowUpRightFromSquare} className="text-xs" aria-hidden="true" />
      <span className="sr-only"> {t('public.brand.newTab')}</span>
    </a>
  );
};

/** Network icons of the brand: neutral `size-11` tiles, named by `aria-label` (§10.2). */
const NetworkIcons = ({ brand }: { brand: CampaignBrandInfo }) => {
  const { t } = useTranslation();
  const profiles = brandSocialProfiles(brand);
  if (profiles.length === 0) return null;
  return (
    <ul aria-label={t('public.brand.networksLabel', { brand: brand.name })} className="flex flex-wrap gap-2">
      {profiles.map((profile) => {
        const network = brandNetworkName(t, profile.network);
        const label = t('public.brand.networkLink', { network, brand: brand.name });
        return (
          <li key={`${profile.network}-${profile.url}`}>
            <a
              href={profile.url}
              target="_blank"
              rel="noopener noreferrer"
              aria-label={label}
              title={label}
              className={cn(
                'grid size-11 place-items-center rounded-md bg-surface-2 text-lg text-foreground',
                'transition-colors duration-150 hover:bg-muted',
                focusRing,
              )}
            >
              <FontAwesomeIcon icon={getBrandNetworkVisual(profile.network).icon} aria-hidden="true" />
            </a>
          </li>
        );
      })}
    </ul>
  );
};

/**
 * Brand of the campaign on the public page and the widget (feature 014, docs/design/brands.md
 * §10.2–§10.3): logo, name, site, the public e-mail (only when the brand shows it), the network
 * icons and, on the page, the extra links. Nothing when the brand has none of these data.
 */
const BrandPublicCard = ({ brand, variant = 'page', idPrefix = 'campaign', className }: BrandPublicCardProps) => {
  const { t } = useTranslation();
  if (!brand || !hasBrandPublicDetails(brand)) return null;
  const siteHost = brandUrlHost(brand.websiteUrl);

  if (variant === 'widget') {
    return (
      <section
        aria-label={t('public.brand.sectionLabel', { brand: brand.name })}
        className={cn('flex flex-col gap-2 border-t border-border px-4 py-3', className)}
      >
        <p className="flex min-w-0 flex-wrap items-center gap-x-2 text-sm text-muted-foreground">
          <span className="min-w-0 text-foreground">
            {withBoldValue(t('public.brand.by', { brand: BOLD_MARK }), brand.name)}
          </span>
          {brand.websiteUrl && siteHost && (
            <>
              <span aria-hidden="true">·</span>
              <ExternalLink href={brand.websiteUrl} icon={faGlobe}>{siteHost}</ExternalLink>
            </>
          )}
          {brand.contactEmail && (
            <>
              <span aria-hidden="true">·</span>
              <a href={`mailto:${brand.contactEmail}`} className={cn(textLinkClasses, 'min-w-0 break-all text-sm')}>
                {brand.contactEmail}
              </a>
            </>
          )}
        </p>
        <NetworkIcons brand={brand} />
      </section>
    );
  }

  const titleId = `${idPrefix}-brand-title`;
  const links = brandExtraLinks(brand);
  return (
    <section
      aria-labelledby={titleId}
      className={cn('rounded-xl border border-border bg-surface p-4 @sm/page:p-5', className)}
    >
      <div className="flex min-w-0 items-center gap-3">
        <BrandLogoFrame src={brand.logoImageUrl} name={brand.name} size="md" />
        <div className="min-w-0">
          <p className="text-xs font-semibold uppercase tracking-wide text-muted-foreground">{t('public.brand.promotedBy')}</p>
          <h2 id={titleId} className="truncate font-display text-xl font-bold">{brand.name}</h2>
        </div>
      </div>
      {(brand.websiteUrl || brand.contactEmail) && (
        <div className="mt-2 flex min-w-0 flex-col">
          {brand.websiteUrl && (
            <ExternalLink href={brand.websiteUrl} icon={faGlobe}>{siteHost ?? brand.websiteUrl}</ExternalLink>
          )}
          {brand.contactEmail && (
            <a href={`mailto:${brand.contactEmail}`} className={cn(textLinkClasses, 'min-w-0 gap-2 text-sm')}>
              <FontAwesomeIcon icon={faEnvelope} className="text-muted-foreground" aria-hidden="true" />
              <span className="min-w-0 break-all">{brand.contactEmail}</span>
            </a>
          )}
        </div>
      )}
      <div className="mt-3">
        <NetworkIcons brand={brand} />
      </div>
      {links.length > 0 && (
        <ul aria-label={t('public.brand.linksLabel', { brand: brand.name })} className="mt-2 flex flex-col">
          {links.map((link) => (
            <li key={link.url} className="min-w-0">
              <ExternalLink href={link.url} icon={faLink}>{link.label || brandUrlHost(link.url) || link.url}</ExternalLink>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
};

export default BrandPublicCard;
