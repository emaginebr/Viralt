import { useCallback, useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faBuilding, faPlus, faRotateRight } from '@fortawesome/free-solid-svg-icons';
import {
  Alert, Button, Card, PageContainer, PageHeader, Skeleton, Spinner, cn,
} from '../../Components/ui';
import { useBrand } from '../../hooks/useBrand';
import type { BrandInfo } from '../../types/brand';
import { groupByOwner } from '../../types/access';
import { useCurrentUserId } from '../../hooks/useCurrentUserId';
import BrandCard, { brandNameLinkId } from './BrandCard';
import { useBrandDelete } from './useBrandDelete';
import { PlanLimitNotice } from '../../Components/PlanLimitNotice';

const LIMIT_NOTE_ID = 'brand-limit-note';

/** "3 de 10 marcas" with the number in bold and a decorative bar (docs/design/brands.md §4.2). */
const UsageIndicator = ({ count, max }: { count: number; max: number }) => {
  const { t } = useTranslation();
  const atLimit = count >= max;
  const ratio = max > 0 ? Math.min(1, count / max) : 1;
  const MARK = '%%USED%%';
  const [before, after] = t('brands.usage', { used: MARK, max }).split(MARK);
  return (
    <p id="brand-usage" className="flex min-h-11 items-center gap-2 text-sm text-muted-foreground">
      <span className="tabular-nums">
        {before}
        <span className="font-semibold text-foreground">{count}</span>
        {after}
      </span>
      <span aria-hidden="true" className="h-1.5 w-20 overflow-hidden rounded-full bg-muted">
        <span
          className={cn('block h-full rounded-full', atLimit ? 'bg-warning' : 'bg-secondary')}
          style={{ width: `${ratio * 100}%` }}
        />
      </span>
    </p>
  );
};

/**
 * "Marcas" (feature 014, docs/design/brands.md §4): brands of the organizer, usage "X de N",
 * creation blocked (but explained) at the limit, deletion with confirmation. Behind RequireAuth.
 */
const BrandListPage = () => {
  const { t } = useTranslation();
  const { brands, count, max, loaded, loading, networks, loadBrands, loadNetworks } = useBrand();
  const userId = useCurrentUserId();
  const [failed, setFailed] = useState<boolean>(false);
  const pageRef = useRef<HTMLDivElement>(null);
  const brandsRef = useRef<BrandInfo[]>(brands);
  brandsRef.current = brands;

  const reload = useCallback(async (): Promise<void> => {
    setFailed(false);
    try {
      await loadBrands();
    } catch {
      setFailed(true);
    }
  }, [loadBrands]);

  useEffect(() => {
    void reload();
    void loadNetworks();
  }, [reload, loadNetworks]);

  useEffect(() => {
    const site = import.meta.env.VITE_WEBSITE_NAME || 'Viralt';
    document.title = `${t('brands.title')} | ${site}`;
  }, [t]);

  /** After a deletion: next card name, else the previous one, else the page h1. */
  const focusAfterDelete = useCallback((deleted: BrandInfo): void => {
    const list = brandsRef.current;
    const index = list.findIndex((item) => item.brandId === deleted.brandId);
    const neighbor = list[index + 1] ?? list[index - 1] ?? null;
    window.setTimeout(() => {
      const target = neighbor && neighbor.brandId !== deleted.brandId
        ? document.getElementById(brandNameLinkId(neighbor.brandId))
        : pageRef.current?.querySelector<HTMLElement>('h1');
      target?.focus();
    }, 0);
  }, []);

  const { requestDelete, modal } = useBrandDelete({
    onDeleted: focusAfterDelete,
    onStale: () => { void reload(); },
  });

  const showLoading = !loaded && !failed;
  // Feature 017: `max` is the plan limit (null = unlimited, no counter nor notice).
  const atLimit = loaded && max !== null && count >= max;

  const newButton = !loaded ? null : atLimit ? (
    <Button
      variant="primary"
      aria-disabled="true"
      aria-describedby={LIMIT_NOTE_ID}
      onClick={(event) => event.preventDefault()}
      className="w-full cursor-not-allowed sm:w-auto"
      leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}
    >
      {t('brands.new')}
    </Button>
  ) : (
    <Button
      asChild
      variant="primary"
      className="w-full sm:w-auto"
      leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}
    >
      <Link to="/brands/new">{t('brands.new')}</Link>
    </Button>
  );

  const renderContent = () => {
    if (showLoading) {
      return (
        <ul role="list" aria-busy="true" className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
          <li className="sr-only"><Spinner label={t('brands.loading')} /></li>
          {[0, 1, 2].map((key) => (
            <li key={key}><Skeleton className="h-56 rounded-lg" /></li>
          ))}
        </ul>
      );
    }
    if (failed) {
      return (
        <Alert
          variant="danger"
          action={(
            <Button
              variant="outline"
              size="sm"
              onClick={() => { void reload(); }}
              loading={loading}
              leftIcon={<FontAwesomeIcon icon={faRotateRight} aria-hidden="true" />}
            >
              {t('brands.retry')}
            </Button>
          )}
        >
          {t('brands.loadFailed')}
        </Alert>
      );
    }
    if (brands.length === 0) {
      return (
        <Card variant="highlight" className="mx-auto flex max-w-xl flex-col items-center gap-4 p-8 text-center">
          <span
            aria-hidden="true"
            className="grid size-14 place-items-center rounded-full bg-accent text-2xl text-accent-foreground shadow-pop-sm"
          >
            <FontAwesomeIcon icon={faBuilding} />
          </span>
          <h2 className="font-display text-xl font-semibold">{t('brands.empty.title')}</h2>
          <p className="max-w-prose text-muted-foreground">{t('brands.empty.text')}</p>
          {!atLimit && (
            <Button
              asChild
              variant="primary"
              size="lg"
              leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}
            >
              <Link to="/brands/new">{t('brands.new')}</Link>
            </Button>
          )}
          {max !== null && <p className="text-sm text-muted-foreground">{t('brands.empty.note', { max })}</p>}
        </Card>
      );
    }
    // Feature 016 (teams.md §6.1): own brands first, then one group per team owner.
    const { own, teams } = groupByOwner(brands, userId);
    const grouped = teams.length > 0 && (own.length > 0 || teams.length > 1);
    const renderGrid = (items: BrandInfo[], labelledBy?: string) => (
      <ul role="list" aria-labelledby={labelledBy} className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
        {items.map((brand) => (
          <li key={brand.brandId}>
            <BrandCard
              brand={brand}
              networks={networks}
              headingLevel={grouped ? 'h3' : 'h2'}
              onDelete={(item) => { void requestDelete(item); }}
            />
          </li>
        ))}
      </ul>
    );
    if (!grouped) return renderGrid([...own, ...teams.flatMap((group) => group.items)]);
    return (
      <div className="flex flex-col gap-8">
        {own.length > 0 && (
          <section aria-labelledby="brands-group-own" className="flex flex-col gap-3">
            <h2 id="brands-group-own" className="font-display text-lg font-semibold">{t('brands.ownGroup')}</h2>
            {renderGrid(own, 'brands-group-own')}
          </section>
        )}
        {teams.map((group) => {
          const headingId = `brands-group-${group.owner.userId}`;
          return (
            <section key={group.owner.userId} aria-labelledby={headingId} className="flex flex-col gap-3">
              <h2 id={headingId} className="font-display text-lg font-semibold">
                {t('access.teamOf', { name: group.owner.name })}
              </h2>
              {renderGrid(group.items, headingId)}
            </section>
          );
        })}
      </div>
    );
  };

  return (
    <PageContainer>
      <div ref={pageRef}>
        <PageHeader
          title={t('brands.title')}
          description={t('brands.description')}
          actions={loaded && !failed ? (
            <>
              {max !== null && <UsageIndicator count={count} max={max} />}
              {newButton}
            </>
          ) : undefined}
        />

        <div className="flex flex-col gap-6">
          {atLimit && !failed && (
            <PlanLimitNotice id={LIMIT_NOTE_ID} limit="brands" max={max} />
          )}

          {renderContent()}
        </div>
      </div>
      {modal}
    </PageContainer>
  );
};

export default BrandListPage;
