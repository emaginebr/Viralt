import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faArrowUpRightFromSquare, faEnvelope, faGlobe } from '@fortawesome/free-solid-svg-icons';
import { Card, CardContent, CardHeader, CardTitle, cn, textLinkClasses } from '../../Components/ui';
import BrandLogoFrame from '../../Components/BrandLogoFrame';
import { BrandNetworkTile } from '../../Components/BrandNetworkTile';
import TeamOwnerBadge from '../../Components/TeamOwnerBadge';
import { BRAND_NETWORK_LINK, type BrandInfo } from '../../types/brand';

export interface BrandReadOnlyViewProps {
  brand: BrandInfo;
  /** Display name of a network (catalog of the API, else the local one). */
  nameOf: (network: number) => string;
}

/** External link that says it opens a new tab. */
const ExternalLink = ({ href, children }: { href: string; children: string }) => {
  const { t } = useTranslation();
  return (
    <a href={href} target="_blank" rel="noopener noreferrer" className={cn(textLinkClasses, 'gap-2 break-all')}>
      {children}
      <FontAwesomeIcon icon={faArrowUpRightFromSquare} className="text-xs" aria-hidden="true" />
      <span className="sr-only">{t('shared.opensNewTab')}</span>
    </a>
  );
};

/**
 * Brand of a team without write permission (feature 016, docs/design/teams.md §6.3): the saved data
 * only, no fields, no "Salvar" and no "Excluir marca".
 */
const BrandReadOnlyView = ({ brand, nameOf }: BrandReadOnlyViewProps) => {
  const { t } = useTranslation();
  const socials = brand.profiles.filter((profile) => profile.network !== BRAND_NETWORK_LINK);
  const links = brand.profiles.filter((profile) => profile.network === BRAND_NETWORK_LINK);

  return (
    <div className="flex flex-col gap-6">
      <Card as="section" aria-labelledby="brand-identity-title">
        <CardHeader className="flex-col gap-1">
          <CardTitle as="h2" id="brand-identity-title">{t('brands.form.identity.title')}</CardTitle>
        </CardHeader>
        <CardContent className="flex items-start gap-4">
          <BrandLogoFrame src={brand.logoImageUrl} name={brand.name} />
          <div className="min-w-0">
            <p className="break-words font-display text-lg font-semibold">{brand.name}</p>
            <TeamOwnerBadge item={brand} className="mt-2" />
          </div>
        </CardContent>
      </Card>

      <Card as="section" aria-labelledby="brand-contact-title">
        <CardHeader className="flex-col gap-1">
          <CardTitle as="h2" id="brand-contact-title">{t('brands.form.contact.title')}</CardTitle>
        </CardHeader>
        <CardContent>
          <dl className="flex flex-col gap-3 text-sm">
            <div className="flex flex-col gap-0.5">
              <dt className="flex items-center gap-2 font-semibold">
                <FontAwesomeIcon icon={faGlobe} className="text-muted-foreground" aria-hidden="true" />
                {t('brands.form.website')}
              </dt>
              <dd>{brand.websiteUrl ? <ExternalLink href={brand.websiteUrl}>{brand.websiteUrl}</ExternalLink> : <span className="text-muted-foreground">{t('brands.card.noWebsite')}</span>}</dd>
            </div>
            <div className="flex flex-col gap-0.5">
              <dt className="flex items-center gap-2 font-semibold">
                <FontAwesomeIcon icon={faEnvelope} className="text-muted-foreground" aria-hidden="true" />
                {t('brands.form.contactEmail')}
              </dt>
              <dd className="break-all">{brand.contactEmail || <span className="text-muted-foreground">—</span>}</dd>
            </div>
          </dl>
        </CardContent>
      </Card>

      <Card as="section" aria-labelledby="brand-profiles-title">
        <CardHeader className="flex-col gap-1">
          <CardTitle as="h2" id="brand-profiles-title">{t('brands.form.profiles.title')}</CardTitle>
        </CardHeader>
        <CardContent>
          {socials.length === 0 ? (
            <p className="text-sm text-muted-foreground">{t('brands.card.noNetworks')}</p>
          ) : (
            <ul className="flex flex-col gap-3">
              {socials.map((profile) => (
                <li key={profile.network} className="flex min-w-0 items-center gap-3 text-sm">
                  <BrandNetworkTile network={profile.network} size="sm" />
                  <span className="sr-only">{nameOf(profile.network)}: </span>
                  <ExternalLink href={profile.url}>{profile.url}</ExternalLink>
                </li>
              ))}
            </ul>
          )}
        </CardContent>
      </Card>

      {links.length > 0 && (
        <Card as="section" aria-labelledby="brand-links-title">
          <CardHeader className="flex-col gap-1">
            <CardTitle as="h2" id="brand-links-title">{t('brands.form.links.title')}</CardTitle>
          </CardHeader>
          <CardContent>
            <ul className="flex flex-col gap-3 text-sm">
              {links.map((link, index) => (
                <li key={`${link.url}-${index}`} className="flex min-w-0 flex-col gap-0.5">
                  <span className="font-semibold">{link.label}</span>
                  <ExternalLink href={link.url}>{link.url}</ExternalLink>
                </li>
              ))}
            </ul>
          </CardContent>
        </Card>
      )}
    </div>
  );
};

export default BrandReadOnlyView;
