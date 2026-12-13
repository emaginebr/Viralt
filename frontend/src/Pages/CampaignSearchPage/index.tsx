import { useCallback, useEffect, useMemo, useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import {
    faBullhorn,
    faChartLine,
    faCode,
    faEllipsisVertical,
    faEye,
    faFilterCircleXmark,
    faImages,
    faPen,
    faPlus,
    faTrash,
    faTrophy,
    faUsers,
} from '@fortawesome/free-solid-svg-icons';
import { useCampaign } from "../../hooks/useCampaign";
import { useBrand } from "../../hooks/useBrand";
import type { CampaignInfo } from "../../types/campaign";
import { PageContainer, PageHeader } from "../../Components/ui/PageContainer";
import { Button, buttonClasses } from "../../Components/ui/Button";
import { Input } from "../../Components/ui/Input";
import { Select } from "../../Components/ui/Select";
import { Alert } from "../../Components/ui/Alert";
import { Table, type TableColumn } from "../../Components/ui/Table";
import { Pagination } from "../../Components/ui/Pagination";
import { DropdownMenu, type DropdownMenuItem } from "../../Components/ui/DropdownMenu";
import TeamOwnerBadge from "../../Components/TeamOwnerBadge";
import { useTeam } from "../../hooks/useTeam";
import { useCurrentUserId } from "../../hooks/useCurrentUserId";
import { useOptionalBilling } from "../../hooks/useBilling";
import { PlanLimitNotice, UsageCounter } from "../../Components/PlanLimitNotice";
import { accessOf, isTeamItem } from "../../types/access";
import { useConfirm } from "../../Components/ui/ConfirmModal";
import { cn, focusRing } from "../../Components/ui/cn";
import Breadcrumb from "../../Components/Breadcrumb";
import { CAMPAIGN_STATUS_VALUES, CampaignStatusBadge, campaignStatusKey, entryTypeKey } from "../../Components/CampaignStatusBadge";
import { usePaginationLabels } from "../../hooks/usePaginationLabels";

const PAGE_SIZE = 9;

/** Router basename (`VITE_SITE_BASENAME`) without the trailing slash ("/" → ""). */
const BASENAME = (import.meta.env.VITE_SITE_BASENAME ?? '').replace(/\/+$/, '');

/** Absolute path of the public page, outside the router (it opens in a new tab). */
const publicCampaignHref = (slug: string): string => `${BASENAME}/c/${encodeURIComponent(slug)}`;

/** Filters kept in the URL (feature 015, R6; `team` feature 016). */
type FilterParam = 'q' | 'status' | 'brand' | 'team';

/** Team filter: `?team=me` (own campaigns) or `?team={ownerUserId}`. */
const TEAM_MINE = 'me';

/** Team memberships of the filter: loading, ready, or failed (filter hidden). */
type TeamsState = 'loading' | 'ready' | 'failed';

/** Brand list of the selector: loading (disabled select), ready, or failed (selector hidden). */
type BrandsState = 'loading' | 'ready' | 'failed';

/** `?brand=` → positive integer id, else null. */
const parsePositiveIntParam = (value: string | null): number | null => {
    if (!value || !/^\d+$/.test(value)) return null;
    const parsed = Number(value);
    return Number.isSafeInteger(parsed) && parsed > 0 ? parsed : null;
};

/** `?status=` → a known campaign status, else null ("Todos"). */
const parseStatusParam = (value: string | null): number | null => {
    if (value === null || !/^\d+$/.test(value)) return null;
    const parsed = Number(value);
    return (CAMPAIGN_STATUS_VALUES as readonly number[]).includes(parsed) ? parsed : null;
};

const CampaignSearchPage = () => {

    const { t, i18n } = useTranslation();
    const navigate = useNavigate();
    const confirm = useConfirm();
    const paginationLabels = usePaginationLabels(t('campaignSearch.paginationNav'));

    const { campaigns, loading, error, loadCampaigns, deleteCampaign, clearError } = useCampaign();
    const { brands, loadBrands } = useBrand();
    const { memberships, loadMemberships } = useTeam();
    const userId = useCurrentUserId();
    const billing = useOptionalBilling();
    const subscription = billing?.subscription ?? null;
    // Feature 017: own campaigns against the plan limit; hidden when unknown or unlimited.
    const campaignUsage = subscription && subscription.limits.campaigns !== null
        ? { current: subscription.usage.campaigns, max: subscription.limits.campaigns }
        : null;
    const loadSubscription = billing?.loadSubscription;
    useEffect(() => {
        if (loadSubscription) void loadSubscription();
    }, [loadSubscription]);

    // Feature 015 (R6): the filters live in the URL (`?q=&status=&brand=`, feature 016 `&team=`),
    // so going back to the list keeps them.
    const [searchParams, setSearchParams] = useSearchParams();
    const searchTerm = searchParams.get('q') ?? '';
    const statusFilter = parseStatusParam(searchParams.get('status'));
    const brandFilter = parsePositiveIntParam(searchParams.get('brand'));
    const teamParam = searchParams.get('team');
    const teamFilter: string | null = teamParam === TEAM_MINE ? TEAM_MINE : parsePositiveIntParam(teamParam) !== null ? teamParam : null;

    const [currentPage, setCurrentPage] = useState(1);
    const [deleteError, setDeleteError] = useState<string | null>(null);
    const [brandsState, setBrandsState] = useState<BrandsState>('loading');
    const [teamsState, setTeamsState] = useState<TeamsState>('loading');

    /** Sets (or removes, when empty) URL filters; `replace` so typing does not pile up history. */
    const updateFilters = useCallback((changes: Partial<Record<FilterParam, string | null>>) => {
        setSearchParams((previous) => {
            const next = new URLSearchParams(previous);
            (Object.keys(changes) as FilterParam[]).forEach((key) => {
                const value = changes[key];
                if (value === null || value === undefined || value === '') next.delete(key);
                else next.set(key, value);
            });
            return next;
        }, { replace: true });
        setCurrentPage(1);
    }, [setSearchParams]);

    useEffect(() => {
        let active = true;
        loadBrands()
            .then(() => { if (active) setBrandsState('ready'); })
            // A brand failure only hides the selector: the list keeps working.
            .catch(() => { if (active) setBrandsState('failed'); });
        return () => { active = false; };
    }, [loadBrands]);

    // Feature 016: the teams the user belongs to (the "Time" filter is hidden without any).
    useEffect(() => {
        let active = true;
        loadMemberships()
            .then(() => { if (active) setTeamsState('ready'); })
            .catch(() => { if (active) setTeamsState('failed'); });
        return () => { active = false; };
    }, [loadMemberships]);

    /** Owner whose campaigns are listed (`?team=`), or null for every team. */
    const teamOwnerId: number | null = teamFilter === TEAM_MINE ? userId : parsePositiveIntParam(teamFilter);

    useEffect(() => {
        // GraphQL MaxPageSize is 50 (offset paging); brand and team are filtered on the server (R6).
        const filter = teamOwnerId !== null ? { brandId: brandFilter, ownerUserId: teamOwnerId } : { brandId: brandFilter };
        loadCampaigns(50, filter).catch(() => { /* handled by context */ });
    }, [loadCampaigns, brandFilter, teamOwnerId]);

    // A team the user left (or a hidden filter) → "Todos os times".
    useEffect(() => {
        if (teamFilter === null || teamFilter === TEAM_MINE || teamsState === 'loading') return;
        const known = teamsState === 'ready' && memberships.some((team) => String(team.ownerUserId) === teamFilter);
        if (!known) updateFilters({ team: null });
    }, [teamFilter, teamsState, memberships, updateFilters]);

    /** Brands of the chosen team (all of them without a team filter). */
    const teamBrands = useMemo(() => {
        if (teamFilter === null) return brands;
        if (teamFilter === TEAM_MINE) return brands.filter((brand) => !isTeamItem(brand, userId));
        return brands.filter((brand) => String(brand.owner?.userId) === teamFilter);
    }, [brands, teamFilter, userId]);

    // A brand that is not in the account any more (deleted), not in the chosen team, or a hidden
    // selector → "Todas as marcas".
    useEffect(() => {
        if (brandFilter === null || brandsState === 'loading') return;
        const known = brandsState === 'ready' && teamBrands.some((brand) => brand.brandId === brandFilter);
        if (!known) updateFilters({ brand: null });
    }, [brandFilter, brandsState, teamBrands, updateFilters]);

    const sortedBrands = useMemo(
        () => [...teamBrands].sort((a, b) => a.name.localeCompare(b.name, i18n.language)),
        [teamBrands, i18n.language],
    );
    const sortedTeams = useMemo(
        () => [...memberships].sort((a, b) => a.ownerName.localeCompare(b.ownerName, i18n.language)),
        [memberships, i18n.language],
    );
    const showTeamFilter = teamsState === 'ready' && memberships.length > 0;
    const showBrandFilter = brandsState === 'loading' || (brandsState === 'ready' && brands.length > 0);
    const selectedBrand = brandFilter === null ? null : brands.find((brand) => brand.brandId === brandFilter) ?? null;
    const selectedBrandLogo = selectedBrand?.logoImageUrl?.trim() || null;

    // Filter campaigns (search and status stay local; the brand came filtered from the server)
    const filteredCampaigns = campaigns.filter((c) => {
        const matchesSearch = !searchTerm.trim() ||
            c.title?.toLowerCase().includes(searchTerm.toLowerCase()) ||
            c.slug?.toLowerCase().includes(searchTerm.toLowerCase());
        const matchesStatus = statusFilter === null || c.status === statusFilter;
        return matchesSearch && matchesStatus;
    });

    // Pagination
    const totalPages = Math.max(1, Math.ceil(filteredCampaigns.length / PAGE_SIZE));
    const paginatedCampaigns = filteredCampaigns.slice(
        (currentPage - 1) * PAGE_SIZE,
        currentPage * PAGE_SIZE
    );

    const hasFilters = Boolean(searchTerm) || statusFilter !== null || brandFilter !== null || teamFilter !== null;

    const handleDelete = async (campaign: CampaignInfo) => {
        const confirmed = await confirm({
            title: t('campaignSearch.deleteTitle', { title: campaign.title }),
            description: t('campaignSearch.deleteDescription', { count: campaign.totalParticipants ?? 0 }),
            confirmLabel: t('campaignSearch.deleteConfirm'),
            cancelLabel: t('shared.cancel'),
            tone: 'danger',
        });
        if (!confirmed) return;
        setDeleteError(null);
        try {
            const result = await deleteCampaign(campaign.campaignId);
            if (result?.sucesso) {
                toast.success(t('campaignSearch.deleted', { title: campaign.title }));
            }
        } catch (err) {
            setDeleteError(err instanceof Error ? err.message : t('campaignSearch.deleteFailed'));
        }
    };

    const clearFilters = () => {
        updateFilters({ q: null, status: null, brand: null, team: null });
    };

    const formatDate = (value: string | null) =>
        value ? new Date(value).toLocaleDateString(i18n.language) : '—';

    /** Public page of the campaign (`/c/{slug}`), opened in a new tab (research R14). */
    const publicLink = (campaign: CampaignInfo) => {
        if (!campaign.slug) return null;
        const label = t('campaignSearch.actions.openPublicNamed', { title: campaign.title });
        return (
            <a
                href={publicCampaignHref(campaign.slug)}
                target="_blank"
                rel="noopener noreferrer"
                aria-label={label}
                title={label}
                className={buttonClasses({ variant: 'ghost', size: 'icon' })}
            >
                <FontAwesomeIcon icon={faEye} aria-hidden="true" />
            </a>
        );
    };

    const iconLink = (to: string, icon: typeof faEye, label: string) => (
        <Link to={to} aria-label={label} title={label} className={buttonClasses({ variant: 'ghost', size: 'icon' })}>
            <FontAwesomeIcon icon={icon} aria-hidden="true" />
        </Link>
    );

    const columns: TableColumn<CampaignInfo>[] = [
        {
            key: 'title',
            header: t('campaignSearch.columns.campaign'),
            rowHeader: true,
            className: 'font-normal',
            accessor: (campaign) => (
                <>
                    <Link
                        to={`/campaigns/${campaign.campaignId}`}
                        className={`rounded-sm font-semibold text-foreground hover:text-primary hover:underline ${focusRing}`}
                    >
                        {campaign.title}
                    </Link>
                    {/* Feature 014: the brand of the campaign. */}
                    {campaign.brand?.name && (
                        <span className="block truncate text-xs font-normal text-muted-foreground">
                            {t('public.brand.by', { brand: campaign.brand.name })}
                        </span>
                    )}
                    {campaign.slug && (
                        <span className="block font-mono text-xs font-normal text-muted-foreground">/c/{campaign.slug}</span>
                    )}
                    {/* Feature 016: campaigns of another owner's team. */}
                    <TeamOwnerBadge item={campaign} className="mt-1 text-xs font-normal" />
                </>
            ),
        },
        {
            key: 'status',
            header: t('campaignSearch.columns.status'),
            accessor: (campaign) => <CampaignStatusBadge status={campaign.status} />,
        },
        {
            key: 'entryType',
            header: t('campaignSearch.columns.type'),
            accessor: (campaign) => t(entryTypeKey(campaign.entryType)),
        },
        {
            key: 'totalParticipants',
            header: t('campaignSearch.columns.participants'),
            numeric: true,
            accessor: (campaign) => (campaign.totalParticipants ?? 0).toLocaleString(i18n.language),
        },
        {
            key: 'totalEntries',
            header: t('campaignSearch.columns.entries'),
            numeric: true,
            accessor: (campaign) => (campaign.totalEntries ?? 0).toLocaleString(i18n.language),
        },
        {
            key: 'endTime',
            header: t('campaignSearch.columns.endsAt'),
            className: 'tabular-nums',
            accessor: (campaign) => formatDate(campaign.endTime),
        },
        {
            key: 'actions',
            header: t('campaignSearch.columns.actions'),
            actions: true,
            className: 'px-2 py-1',
            accessor: (campaign) => {
                // Feature 016 (teams.md §6.3): read access hides Editar / Moderar / Excluir.
                const access = accessOf(campaign);
                const items: DropdownMenuItem[] = [
                    {
                        label: t('campaignSearch.actions.participants'),
                        icon: <FontAwesomeIcon icon={faUsers} className="w-4 text-muted-foreground" />,
                        onSelect: () => navigate(`/campaigns/${campaign.campaignId}/participants`),
                    },
                ];
                if (access.canViewPersonalData) {
                    items.push({
                        label: t('campaignSearch.actions.submissions'),
                        icon: <FontAwesomeIcon icon={faImages} className="w-4 text-muted-foreground" />,
                        onSelect: () => navigate(`/campaigns/${campaign.campaignId}/submissions`),
                    });
                }
                items.push(
                    {
                        label: access.canViewPersonalData ? t('campaignSearch.actions.winners') : t('campaignSearch.actions.winnersView'),
                        icon: <FontAwesomeIcon icon={faTrophy} className="w-4 text-muted-foreground" />,
                        onSelect: () => navigate(`/campaigns/${campaign.campaignId}/winners`),
                    },
                    {
                        label: t('campaignSearch.actions.embed'),
                        icon: <FontAwesomeIcon icon={faCode} className="w-4 text-muted-foreground" />,
                        onSelect: () => navigate(`/campaigns/${campaign.campaignId}`),
                    },
                );
                if (access.canWrite) {
                    items.push(
                        { type: 'separator' },
                        {
                            label: t('campaignSearch.actions.delete'),
                            icon: <FontAwesomeIcon icon={faTrash} className="w-4" />,
                            destructive: true,
                            // Deferred so the menu finishes closing before the AlertDialog opens.
                            onSelect: () => { window.setTimeout(() => { void handleDelete(campaign); }, 0); },
                        },
                    );
                }
                return (
                    <div className="flex items-center justify-end">
                        {publicLink(campaign)}
                        {access.canWrite
                            ? iconLink(`/campaigns/${campaign.campaignId}/edit`, faPen, t('campaignSearch.actions.editNamed', { title: campaign.title }))
                            : iconLink(`/campaigns/${campaign.campaignId}`, faChartLine, t('campaignSearch.actions.viewNamed', { title: campaign.title }))}
                        <DropdownMenu
                            align="end"
                            trigger={
                                <Button
                                    variant="ghost"
                                    size="icon"
                                    aria-label={t('campaignSearch.actions.moreNamed', { title: campaign.title })}
                                >
                                    <FontAwesomeIcon icon={faEllipsisVertical} aria-hidden="true" />
                                </Button>
                            }
                            items={items}
                        />
                    </div>
                );
            },
        },
    ];

    const caption = t('campaignSearch.caption', { page: currentPage, total: totalPages });

    return (
        <PageContainer>
            <PageHeader
                breadcrumb={
                    <Breadcrumb
                        className="mb-1"
                        label={t('shared.breadcrumb')}
                        items={[
                            { label: t('layout.nav.dashboard'), to: '/admin/dashboard' },
                            { label: t('campaignSearch.title') },
                        ]}
                    />
                }
                title={t('campaignSearch.title')}
                description={t('campaignSearch.description')}
                actions={
                    <div className="flex flex-wrap items-center gap-3">
                        {campaignUsage && (
                            <UsageCounter current={campaignUsage.current} max={campaignUsage.max} item={t('planLimit.items.campaigns')} />
                        )}
                        <Button
                            asChild
                            leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}
                        >
                            <Link to="/campaigns/new">{t('layout.nav.newCampaign')}</Link>
                        </Button>
                    </div>
                }
            />

            {/* Feature 017 (pricing.md §5.2): campaign limit of the plan (only when known). */}
            {campaignUsage && campaignUsage.current >= campaignUsage.max && (
                <PlanLimitNotice limit="campaigns" max={campaignUsage.max} className="mb-6" />
            )}

            {(error || deleteError) && (
                <Alert
                    variant="danger"
                    className="mb-6"
                    dismissible
                    dismissLabel={t('shared.dismissAlert')}
                    onDismiss={() => { clearError(); setDeleteError(null); }}
                >
                    {error || deleteError}
                </Alert>
            )}

            <form
                role="search"
                aria-label={t('campaignSearch.filtersLabel')}
                onSubmit={(e) => e.preventDefault()}
                className={cn(
                    'mb-4 grid gap-3 sm:items-end',
                    showBrandFilter && showTeamFilter
                        ? 'sm:grid-cols-[1fr_12rem_14rem_14rem_auto]'
                        : showBrandFilter || showTeamFilter ? 'sm:grid-cols-[1fr_12rem_14rem_auto]' : 'sm:grid-cols-[1fr_12rem_auto]',
                )}
            >
                <Input
                    variant="search"
                    label={t('campaignSearch.searchLabel')}
                    hideLabel={false}
                    placeholder={t('campaignSearch.searchPlaceholder')}
                    value={searchTerm}
                    onChange={(e) => updateFilters({ q: e.target.value })}
                />
                <Select
                    label={t('campaignSearch.statusLabel')}
                    value={statusFilter === null ? '' : String(statusFilter)}
                    onChange={(e) => updateFilters({ status: e.target.value })}
                    options={[
                        { value: '', label: t('campaignSearch.allStatuses') },
                        ...CAMPAIGN_STATUS_VALUES.map((status) => ({ value: String(status), label: t(campaignStatusKey(status)) })),
                    ]}
                />
                {/* Feature 016 (teams.md §6.2): team filter, only with at least one membership. */}
                {showTeamFilter && (
                    <Select
                        label={t('campaignSearch.teamLabel')}
                        value={teamFilter ?? ''}
                        onChange={(e) => updateFilters({ team: e.target.value })}
                        options={[
                            { value: '', label: t('campaignSearch.teamAll') },
                            { value: TEAM_MINE, label: t('campaignSearch.teamMine') },
                            ...sortedTeams.map((team) => ({
                                value: String(team.ownerUserId),
                                label: t('access.teamOf', { name: team.ownerName }),
                            })),
                        ]}
                    />
                )}
                {/* Feature 015 (campaign-detail.md §7): brand filter, hidden with 0 brands. */}
                {showBrandFilter && (
                    brandsState === 'loading' ? (
                        <Select
                            label={t('campaignSearch.brandLabel')}
                            disabled
                            value=""
                            onChange={() => undefined}
                            options={[{ value: '', label: t('campaignSearch.brandLoading') }]}
                        />
                    ) : (
                        <Select
                            label={t('campaignSearch.brandLabel')}
                            value={selectedBrand ? String(selectedBrand.brandId) : ''}
                            onChange={(e) => updateFilters({ brand: e.target.value })}
                            startAdornment={selectedBrandLogo ? (
                                <img
                                    src={selectedBrandLogo}
                                    alt=""
                                    data-testid="brand-filter-logo"
                                    className="size-5 rounded-sm bg-surface object-contain ring-1 ring-border"
                                />
                            ) : undefined}
                            options={[
                                { value: '', label: t('campaignSearch.brandAll') },
                                ...sortedBrands.map((brand) => ({ value: String(brand.brandId), label: brand.name })),
                            ]}
                        />
                    )
                )}
                <Button
                    type="button"
                    variant="ghost"
                    disabled={!hasFilters}
                    leftIcon={<FontAwesomeIcon icon={faFilterCircleXmark} aria-hidden="true" />}
                    onClick={clearFilters}
                >
                    {t('shared.clearFilters')}
                </Button>
            </form>

            <p className="sr-only" aria-live="polite">
                {loading ? '' : t('campaignSearch.resultCount', { count: filteredCampaigns.length })}
            </p>

            <Table
                columns={columns}
                rows={paginatedCampaigns}
                caption={caption}
                rowKey={(campaign) => campaign.campaignId}
                loading={loading}
                className="[&_table]:min-w-4xl"
                empty={
                    <div className="flex flex-col items-center gap-3 py-4">
                        <FontAwesomeIcon icon={faBullhorn} className="text-2xl" aria-hidden="true" />
                        <p>
                            {brandFilter !== null
                                ? t('campaignSearch.emptyBrand')
                                : teamFilter !== null ? t('campaignSearch.emptyTeam')
                                : hasFilters ? t('campaignSearch.emptyFiltered') : t('campaignSearch.empty')}
                        </p>
                        {hasFilters ? (
                            <Button variant="outline" size="sm" onClick={clearFilters}>{t('shared.clearFilters')}</Button>
                        ) : (
                            <Button asChild size="sm" leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}>
                                <Link to="/campaigns/new">{t('layout.nav.newCampaign')}</Link>
                            </Button>
                        )}
                    </div>
                }
            />

            {totalPages > 1 && (
                <Pagination
                    className="mt-4"
                    page={currentPage}
                    totalPages={totalPages}
                    totalItems={filteredCampaigns.length}
                    pageSize={PAGE_SIZE}
                    onChange={setCurrentPage}
                    labels={paginationLabels}
                />
            )}
        </PageContainer>
    );
};

export default CampaignSearchPage;
