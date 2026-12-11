import { Link, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faBullhorn, faEllipsisVertical, faEye, faPen, faPlus, faTrashCan,
} from '@fortawesome/free-solid-svg-icons';
import { Button, Card, DropdownMenu, cn, focusRing, type DropdownMenuItem } from '../../Components/ui';
import TeamOwnerBadge from '../../Components/TeamOwnerBadge';
import { useCurrentUserId } from '../../hooks/useCurrentUserId';
import { accessOf, isOwnItem } from '../../types/access';
import BrandLogoFrame from '../../Components/BrandLogoFrame';
import { BrandNetworkTile, brandNetworkName } from '../../Components/BrandNetworkTile';
import { brandUrlHost } from '../../Services/brandNetworkCatalog';
import { BRAND_NETWORK_LINK, type BrandInfo, type BrandNetworkInfo } from '../../types/brand';

/** Network tiles shown before the "+N" chip. */
const MAX_TILES = 6;

/** Id of the brand name link (focus target after a deletion). */
export const brandNameLinkId = (brandId: number): string => `brand-${brandId}-link`;

export interface BrandCardProps {
  brand: BrandInfo;
  networks: BrandNetworkInfo[];
  onDelete: (brand: BrandInfo) => void;
  /** `h3` when the list has group headings (feature 016). */
  headingLevel?: 'h2' | 'h3';
}

/**
 * Brand card of the list (docs/design/brands.md §4.4). Feature 016 (teams.md §6.1): team brands get
 * the "Time de {dono}" badges; without `canWrite` "Editar" becomes "Ver" and "Nova campanha" is
 * hidden; "Excluir marca" only for the owner.
 */
const BrandCard = ({ brand, networks, onDelete, headingLevel = 'h2' }: BrandCardProps) => {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const userId = useCurrentUserId();
  const canWrite = accessOf(brand).canWrite;
  const isOwner = isOwnItem(brand, userId);
  const Heading = headingLevel;
  const menuItems: DropdownMenuItem[] = [];
  if (canWrite) {
    menuItems.push({
      label: t('brands.card.newCampaign'),
      icon: <FontAwesomeIcon icon={faPlus} className="w-4 text-muted-foreground" />,
      onSelect: () => navigate(`/campaigns/new?brandId=${brand.brandId}`),
    });
  }
  if (isOwner) {
    if (menuItems.length > 0) menuItems.push({ type: 'separator' });
    menuItems.push({
      label: t('brands.card.delete'),
      icon: <FontAwesomeIcon icon={faTrashCan} className="w-4" />,
      destructive: true,
      // Deferred so the menu finishes closing before the dialog opens.
      onSelect: () => { window.setTimeout(() => onDelete(brand), 0); },
    });
  }
  const nameId = `brand-${brand.brandId}-name`;
  const host = brandUrlHost(brand.websiteUrl);
  const socials = brand.profiles.filter((profile) => profile.network !== BRAND_NETWORK_LINK);
  const extraLinks = brand.profiles.length - socials.length;
  const shown = socials.slice(0, MAX_TILES);
  const hidden = socials.length - shown.length;
  const apiName = (network: number): string | undefined => networks.find((item) => item.network === network)?.name;

  return (
    <Card as="article" aria-labelledby={nameId} className="flex h-full flex-col gap-4 p-5">
      <div className="flex min-w-0 items-start gap-3">
        <BrandLogoFrame src={brand.logoImageUrl} name={brand.name} />
        <div className="min-w-0 flex-1">
          <Heading id={nameId} className="line-clamp-2 break-words font-display text-lg font-semibold">
            <Link
              id={brandNameLinkId(brand.brandId)}
              to={`/brands/${brand.brandId}`}
              className={cn('rounded-sm text-foreground hover:underline', focusRing)}
            >
              {brand.name}
            </Link>
          </Heading>
          <p className="truncate text-sm text-muted-foreground" title={brand.websiteUrl ?? undefined}>
            {host ?? t('brands.card.noWebsite')}
          </p>
          <TeamOwnerBadge item={brand} className="mt-2" />
        </div>
      </div>

      <p className="flex items-center gap-2 text-sm">
        <FontAwesomeIcon icon={faBullhorn} className="text-muted-foreground" aria-hidden="true" />
        {t('brands.campaignCount', { count: brand.campaignCount })}
      </p>

      {socials.length === 0 && extraLinks === 0 ? (
        <p className="text-sm text-muted-foreground">{t('brands.card.noNetworks')}</p>
      ) : (
        <ul aria-label={t('brands.card.networksLabel', { name: brand.name })} className="flex flex-wrap gap-1.5">
          {shown.map((profile) => (
            <li key={profile.network}>
              <BrandNetworkTile network={profile.network} size="sm" />
              <span className="sr-only">{brandNetworkName(t, profile.network, apiName(profile.network))}</span>
            </li>
          ))}
          {hidden > 0 && (
            <li className="grid size-7 place-items-center rounded-md bg-muted text-xs font-semibold text-muted-foreground">
              <span aria-hidden="true">+{hidden}</span>
              <span className="sr-only">{t('brands.card.more', { count: hidden })}</span>
            </li>
          )}
          {extraLinks > 0 && (
            <li className="sr-only">{t('brands.card.extraLinks', { count: extraLinks })}</li>
          )}
        </ul>
      )}

      <div className="mt-auto flex items-center justify-between gap-2 border-t border-border pt-4">
        <Button
          asChild
          variant="outline"
          size="sm"
          leftIcon={<FontAwesomeIcon icon={canWrite ? faPen : faEye} aria-hidden="true" />}
        >
          <Link
            to={`/brands/${brand.brandId}`}
            aria-label={t(canWrite ? 'brands.card.editAria' : 'brands.card.viewAria', { name: brand.name })}
          >
            {canWrite ? t('brands.card.edit') : t('brands.view')}
          </Link>
        </Button>
        {menuItems.length > 0 && (
          <DropdownMenu
            align="end"
            trigger={
              <Button variant="ghost" size="icon" aria-label={t('brands.card.moreActions', { name: brand.name })}>
                <FontAwesomeIcon icon={faEllipsisVertical} aria-hidden="true" />
              </Button>
            }
            items={menuItems}
          />
        )}
      </div>
    </Card>
  );
};

export default BrandCard;
