import { useEffect, useState, type ReactNode } from "react";
import { Link } from "react-router-dom";
import { useTranslation } from "react-i18next";
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
    faBullhorn, faChartLine, faChevronRight, faPlus, faTicket, faUsers, type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { analyticsService } from "../../Services/analyticsService";
import type { DashboardAnalytics } from "../../types/analytics";
import { Alert, Card, PageContainer, PageHeader, Spinner, cn, focusRing } from "../../Components/ui";

interface IStatCard {
    icon: IconDefinition;
    iconClass: string;
    value: number;
    label: string;
}

interface IShortcut {
    to: string;
    icon: IconDefinition;
    label: string;
}

const DashboardPage = () => {

    const { t } = useTranslation();

    const [dashboardAnalytics, setDashboardAnalytics] = useState<DashboardAnalytics | null>(null);
    const [analyticsLoading, setAnalyticsLoading] = useState(true);

    useEffect(() => {
        analyticsService.getDashboardAnalytics()
            .then((data) => setDashboardAnalytics(data))
            .catch(() => { /* non-critical */ })
            .finally(() => setAnalyticsLoading(false));
    }, []);

    const statCards: IStatCard[] = dashboardAnalytics ? [
        { icon: faBullhorn, iconClass: "bg-primary-subtle text-primary", value: dashboardAnalytics.activeCampaigns, label: t('adminUi.dashboard.activeCampaigns') },
        { icon: faUsers, iconClass: "bg-success-subtle text-success", value: dashboardAnalytics.totalParticipantsAll, label: t('adminUi.dashboard.totalParticipants') },
        { icon: faTicket, iconClass: "bg-warning-subtle text-warning", value: dashboardAnalytics.totalEntriesAll, label: t('adminUi.dashboard.totalEntries') },
    ] : [];

    let analyticsContent: ReactNode;
    if (analyticsLoading) {
        analyticsContent = (
            <div className="flex justify-center py-6">
                <Spinner label={t('loading')} showLabel />
            </div>
        );
    }
    else if (dashboardAnalytics) {
        analyticsContent = (
            <dl className="grid gap-4 md:grid-cols-3">
                {statCards.map((stat) => (
                    // Each card is a <div> group that directly holds only its <dt>/<dd> pair (valid <dl>);
                    // the decorative icon lives inside the <dd>, positioned against the card.
                    <Card key={stat.label} className="relative flex min-h-[5.5rem] flex-col justify-center p-5 pl-[5.25rem]">
                        <dt className="text-sm text-muted-foreground">{stat.label}</dt>
                        <dd className="order-first font-display text-3xl font-extrabold tabular-nums">
                            <span aria-hidden="true" className={cn("absolute left-5 top-1/2 inline-flex size-12 -translate-y-1/2 items-center justify-center rounded-md text-xl", stat.iconClass)}>
                                <FontAwesomeIcon icon={stat.icon} fixedWidth />
                            </span>
                            {stat.value}
                        </dd>
                    </Card>
                ))}
            </dl>
        );
    }
    else {
        analyticsContent = <Alert variant="info">{t('adminUi.dashboard.noAnalytics')}</Alert>;
    }

    const shortcuts: IShortcut[] = [
        { to: "/campaigns", icon: faBullhorn, label: t('layout.nav.campaigns') },
        { to: "/campaigns/new", icon: faPlus, label: t('layout.nav.newCampaign') },
    ];

    return (
        <PageContainer className="flex flex-col gap-8">
            <PageHeader title={t('adminUi.dashboard.title')} className="-mb-6" />

            {/* Campaign Analytics Overview */}
            <section aria-labelledby="dashboard-analytics-title" aria-busy={analyticsLoading || undefined} className="flex flex-col gap-4">
                <h2 id="dashboard-analytics-title" className="flex items-center gap-2 font-display text-xl font-bold">
                    <FontAwesomeIcon icon={faChartLine} fixedWidth aria-hidden="true" className="text-primary" />
                    {t('adminUi.dashboard.analyticsTitle')}
                </h2>
                {analyticsContent}
            </section>

            <Card className="overflow-hidden lg:max-w-md">
                <nav aria-label={t('adminUi.dashboard.shortcuts')}>
                    <ul className="divide-y divide-border">
                        {shortcuts.map((item) => (
                            <li key={item.to}>
                                <Link
                                    to={item.to}
                                    className={cn(
                                        'flex min-h-14 items-center gap-3 px-5 py-3 text-sm font-semibold text-foreground transition-colors duration-150 hover:bg-muted',
                                        focusRing,
                                        'focus-visible:-outline-offset-2',
                                    )}
                                >
                                    <FontAwesomeIcon icon={item.icon} fixedWidth aria-hidden="true" className="text-muted-foreground" />
                                    <span className="flex-1">{item.label}</span>
                                    <FontAwesomeIcon icon={faChevronRight} aria-hidden="true" className="text-xs text-muted-foreground" />
                                </Link>
                            </li>
                        ))}
                    </ul>
                </nav>
            </Card>
        </PageContainer>
    );
};

export default DashboardPage;
