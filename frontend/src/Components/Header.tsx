import { useRef, useState, type MutableRefObject, type ReactNode } from "react";
import { useTranslation } from "react-i18next";
import { Link, useLocation, useNavigate } from "react-router-dom";
import * as DialogPrimitive from "@radix-ui/react-dialog";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import {
    faAnglesLeft,
    faAnglesRight,
    faBars,
    faBuilding,
    faBullhorn,
    faChevronDown,
    faGaugeHigh,
    faGem,
    faHouse,
    faImage,
    faKey,
    faLock,
    faPen,
    faPlus,
    faRightFromBracket,
    faRightToBracket,
    faTags,
    faUserGroup,
    faXmark,
    type IconDefinition,
} from "@fortawesome/free-solid-svg-icons";
import { useAuth } from "../hooks/useAuth";
import { useOptionalBilling } from "../hooks/useBilling";
import { planName } from "./billing/planFormat";
import { useImage } from "../hooks/useImage";
import { PANEL_SIDEBAR_ID } from "../hooks/useSidebarCollapsed";
import { ImageModal, ImageTypeEnum } from "./ImageModal";
import { LanguageSelect, MenuLanguage } from "./Functions";
import BrandLogo from "./BrandLogo";
import { Avatar } from "./ui/Avatar";
import { Button } from "./ui/Button";
import { DropdownMenu, type DropdownMenuItem } from "./ui/DropdownMenu";
import { cn, focusRing } from "./ui/cn";

export type HeaderVariant = 'panel' | 'public';

interface HeaderProps {
    /** `panel`: sidebar + top bar (§13.1). `public`: top header with right drawer (§28). */
    variant?: HeaderVariant;
    /** Panel only (lg+): sidebar collapsed to the brand mark + icons. Owned by the Layout. */
    sidebarCollapsed?: boolean;
    /** Panel only: toggles the sidebar; without it the collapse button is not rendered. */
    onToggleSidebar?: () => void;
}

/** Sidebar widths; the Layout uses the same values for its left padding (lg:pl-64 / lg:pl-18). */
const SIDEBAR_WIDTH_CLASSES = { expanded: 'w-64', collapsed: 'w-18' } as const;

interface NavItem {
    to: string;
    labelKey: string;
    icon: IconDefinition;
    /** Active-state matcher; defaults to an exact match. */
    match?: (path: string) => boolean;
    /** Feature 017: shows the name of the account plan at the right (when known). */
    showPlan?: boolean;
}

interface NavGroup {
    id: string;
    labelKey: string;
    items: NavItem[];
}

const startsWith = (prefix: string) => (path: string) => path === prefix || path.startsWith(`${prefix}/`);

const PANEL_NAV: NavGroup[] = [
    {
        id: 'campaigns',
        labelKey: 'layout.groups.campaigns',
        items: [
            {
                to: '/admin/dashboard',
                labelKey: 'layout.nav.dashboard',
                icon: faGaugeHigh,
                match: (path) => path === '/admin' || path === '/admin/dashboard',
            },
            // Feature 014 (docs/design/brands.md §2): the brand is the unit above the campaign.
            {
                to: '/brands',
                labelKey: 'layout.nav.brands',
                icon: faBuilding,
                match: startsWith('/brands'),
            },
            {
                to: '/campaigns',
                labelKey: 'layout.nav.campaigns',
                icon: faBullhorn,
                match: (path) => startsWith('/campaigns')(path) && path !== '/campaigns/new',
            },
            { to: '/campaigns/new', labelKey: 'layout.nav.newCampaign', icon: faPlus },
        ],
    },
    {
        id: 'account',
        labelKey: 'layout.groups.account',
        items: [
            // Feature 016 (docs/design/teams.md §5): the organizer's team and invites.
            {
                to: '/team',
                labelKey: 'layout.nav.team',
                icon: faUserGroup,
                match: startsWith('/team'),
            },
            {
                to: '/account/access-tokens',
                labelKey: 'layout.nav.accessTokens',
                icon: faKey,
                match: startsWith('/account/access-tokens'),
            },
            // Feature 017 (docs/design/pricing.md §5.6): plan and payments, with the plan name.
            {
                to: '/account/plan',
                labelKey: 'layout.nav.plan',
                icon: faGem,
                match: startsWith('/account/plan'),
                showPlan: true,
            },
        ],
    },
];

const PUBLIC_NAV: NavItem[] = [
    { to: '/', labelKey: 'layout.nav.home', icon: faHouse },
    { to: '/campaigns', labelKey: 'layout.nav.myCampaigns', icon: faBullhorn, match: startsWith('/campaigns') },
    // Feature 017 (docs/design/pricing.md §2.6): pricing table of the home.
    { to: '/#planos', labelKey: 'layout.nav.plans', icon: faTags, match: () => false },
];

const isActive = (item: NavItem, path: string) => (item.match ? item.match(path) : path === item.to);

/** Sidebar item (components.md §18.1): active = amber bar + surface-2 + weight (not color only). */
const sidebarLinkClasses = (active: boolean, collapsed = false) =>
    cn(
        'group/nav flex min-h-11 items-center rounded-md text-sm font-medium transition-colors duration-150',
        collapsed ? 'justify-center px-0' : 'gap-3 px-3',
        focusRing,
        active
            ? 'relative bg-surface-2 font-semibold text-foreground before:absolute before:inset-y-2.5 before:left-0 before:w-1 before:rounded-full before:bg-accent'
            : 'text-muted-foreground hover:bg-surface-2 hover:text-foreground',
    );

interface BrandProps {
    onNavigate?: () => void;
    /** Shows only the mark below 360 px of viewport (mobile top bar). */
    compact?: boolean;
    /** Always shows only the mark (collapsed sidebar, components.md §20). */
    mark?: boolean;
}

/** Brand logo linking home (components.md §18, data-model §1). */
const Brand = ({ onNavigate, compact = false, mark = false }: BrandProps) => {
    const projectName = import.meta.env.VITE_PROJECT_NAME || 'Viralt';
    return (
        <Link
            to="/"
            onClick={onNavigate}
            aria-label={projectName}
            className={cn('flex min-h-11 shrink-0 items-center rounded-md', mark && 'min-w-11 justify-center', focusRing)}
        >
            {mark ? (
                <BrandLogo variant="mark" className="h-8" />
            ) : compact ? (
                <>
                    <BrandLogo variant="mark" className="h-8 min-[360px]:hidden" />
                    <BrandLogo className="hidden h-9 min-[360px]:block" />
                </>
            ) : (
                <BrandLogo className="h-9" />
            )}
        </Link>
    );
};

interface PanelNavProps {
    label: string;
    idPrefix: string;
    path: string;
    onNavigate?: () => void;
    /**
     * Icons only (collapsed sidebar): group titles and labels become `sr-only`, so every link
     * keeps its accessible name; `title` shows the label on hover.
     */
    collapsed?: boolean;
}

/** Sidebar navigation (also reused inside the mobile drawer). */
const PanelNav = ({ label, idPrefix, path, onNavigate, collapsed = false }: PanelNavProps) => {
    const { t } = useTranslation();
    const currentPlanKey = useOptionalBilling()?.currentPlanKey ?? null;
    return (
        <nav aria-label={label} className="flex-1 overflow-y-auto overflow-x-hidden px-3 py-4">
            {PANEL_NAV.map((group, index) => {
                const headingId = `${idPrefix}-${group.id}`;
                return (
                    <div key={group.id}>
                        {collapsed && index > 0 && <div className="mx-2 my-3 h-px bg-border" aria-hidden="true" />}
                        <h2
                            id={headingId}
                            className={
                                collapsed
                                    ? 'sr-only'
                                    : 'truncate px-3 pb-1 pt-4 font-sans text-xs font-semibold uppercase tracking-wide text-muted-foreground'
                            }
                        >
                            {t(group.labelKey)}
                        </h2>
                        <ul aria-labelledby={headingId} className="flex flex-col gap-0.5">
                            {group.items.map((item) => {
                                const active = isActive(item, path);
                                return (
                                    <li key={item.to}>
                                        <Link
                                            to={item.to}
                                            onClick={onNavigate}
                                            aria-current={active ? 'page' : undefined}
                                            title={collapsed ? t(item.labelKey) : undefined}
                                            className={sidebarLinkClasses(active, collapsed)}
                                        >
                                            <FontAwesomeIcon
                                                icon={item.icon}
                                                className={cn('w-5 shrink-0 text-center', active && 'text-accent')}
                                                aria-hidden="true"
                                            />
                                            <span className={collapsed ? 'sr-only' : 'truncate'}>
                                                {t(item.labelKey)}
                                            </span>
                                            {item.showPlan && currentPlanKey && !collapsed && (
                                                <span className="ml-auto truncate pl-2 text-xs font-normal text-muted-foreground">
                                                    <span className="sr-only">: </span>
                                                    {planName(t, currentPlanKey)}
                                                </span>
                                            )}
                                        </Link>
                                    </li>
                                );
                            })}
                        </ul>
                    </div>
                );
            })}
        </nav>
    );
};

interface DrawerProps {
    open: boolean;
    onOpenChange: (open: boolean) => void;
    side: 'left' | 'right';
    /** Set to true right before a link navigates, so focus goes to the new page's h1. */
    navigatedRef: MutableRefObject<boolean>;
    trigger: ReactNode;
    children: ReactNode;
}

/** Mobile menu as a side panel over Radix Dialog: focus trap, Esc and focus return (§13.1, §28). */
const Drawer = ({ open, onOpenChange, side, navigatedRef, trigger, children }: DrawerProps) => {
    const { t } = useTranslation();
    return (
        <DialogPrimitive.Root open={open} onOpenChange={onOpenChange}>
            <DialogPrimitive.Trigger asChild>{trigger}</DialogPrimitive.Trigger>
            <DialogPrimitive.Portal>
                <DialogPrimitive.Overlay className="fixed inset-0 z-50 bg-overlay/70 motion-safe:data-[state=open]:animate-fade-in" />
                <DialogPrimitive.Content
                    data-tone="dark"
                    aria-describedby={undefined}
                    onCloseAutoFocus={(event) => {
                        // After a navigation the Layout moves focus to the new page's h1.
                        if (navigatedRef.current) {
                            event.preventDefault();
                            navigatedRef.current = false;
                        }
                    }}
                    className={cn(
                        'fixed inset-y-0 z-50 flex max-w-[85vw] flex-col bg-surface text-surface-foreground shadow-lg focus-visible:outline-none',
                        side === 'left'
                            ? 'left-0 w-72 border-r border-border motion-safe:data-[state=open]:animate-slide-in-left'
                            : 'right-0 w-80 border-l border-border motion-safe:data-[state=open]:animate-fade-in',
                    )}
                >
                    <DialogPrimitive.Title className="sr-only">{t('layout.menuTitle')}</DialogPrimitive.Title>
                    {children}
                </DialogPrimitive.Content>
            </DialogPrimitive.Portal>
        </DialogPrimitive.Root>
    );
};

const DrawerClose = () => {
    const { t } = useTranslation();
    return (
        <DialogPrimitive.Close asChild>
            <Button
                variant="ghost"
                size="icon"
                aria-label={t('layout.closeMenu')}
            >
                <FontAwesomeIcon icon={faXmark} className="text-lg" aria-hidden="true" />
            </Button>
        </DialogPrimitive.Close>
    );
};

const Header = ({ variant = 'panel', sidebarCollapsed = false, onToggleSidebar }: HeaderProps) => {
    const { t } = useTranslation();
    const navigate = useNavigate();
    const location = useLocation();
    const { user: session, logout } = useAuth();
    const { userImage } = useImage();
    const currentPlanKey = useOptionalBilling()?.currentPlanKey ?? null;

    const [showImageModal, setShowImageModal] = useState<boolean>(false);
    const [drawerOpen, setDrawerOpen] = useState<boolean>(false);
    const navigatedRef = useRef<boolean>(false);

    const closeDrawerOnNavigate = () => {
        navigatedRef.current = true;
        setDrawerOpen(false);
    };

    const handleLogout = () => {
        setDrawerOpen(false);
        logout();
        navigate("/account/login", { replace: true });
    };

    const userMenuItems: DropdownMenuItem[] = [
        { type: 'label', label: t('layout.myAccount') },
        {
            label: t('change_picture'),
            icon: <FontAwesomeIcon icon={faImage} className="w-4 text-muted-foreground" />,
            // Deferred so the menu finishes closing before the Dialog opens.
            onSelect: () => { window.setTimeout(() => setShowImageModal(true), 0); },
        },
        {
            label: t('edit_account'),
            icon: <FontAwesomeIcon icon={faPen} className="w-4 text-muted-foreground" />,
            onSelect: () => navigate("/account/edit-account"),
        },
        {
            label: t('change_password'),
            icon: <FontAwesomeIcon icon={faLock} className="w-4 text-muted-foreground" />,
            onSelect: () => navigate("/account/change-password"),
        },
        {
            label: t('access_tokens.menu'),
            icon: <FontAwesomeIcon icon={faKey} className="w-4 text-muted-foreground" />,
            onSelect: () => navigate("/account/access-tokens"),
        },
        {
            // Feature 017: plan and payments (with the plan name when known).
            label: currentPlanKey ? `${t('billing.menu')} · ${planName(t, currentPlanKey)}` : t('billing.menu'),
            icon: <FontAwesomeIcon icon={faGem} className="w-4 text-muted-foreground" />,
            onSelect: () => navigate("/account/plan"),
        },
        { type: 'separator' },
        {
            label: t('logout'),
            icon: <FontAwesomeIcon icon={faRightFromBracket} className="w-4" />,
            destructive: true,
            onSelect: handleLogout,
        },
    ];

    const userMenu = session ? (
        <DropdownMenu
            align="end"
            items={userMenuItems}
            trigger={
                <Button variant="ghost" size="sm" className="group pl-1.5">
                    <Avatar name={session.name} src={userImage ?? undefined} size="sm" />
                    <span className="hidden max-w-40 truncate sm:inline">{session.name}</span>
                    <span className="sr-only sm:hidden">{t('layout.accountOf', { name: session.name })}</span>
                    <FontAwesomeIcon
                        icon={faChevronDown}
                        aria-hidden="true"
                        className="text-xs motion-safe:transition-transform group-data-[state=open]:rotate-180"
                    />
                </Button>
            }
        />
    ) : (
        <Button
            asChild
            variant="outline"
            size="sm"
            leftIcon={<FontAwesomeIcon icon={faRightToBracket} aria-hidden="true" />}
        >
            <Link to="/account/login">{t('layout.signIn')}</Link>
        </Button>
    );

    const imageModal = (
        <ImageModal
            Image={ImageTypeEnum.User}
            show={showImageModal}
            onClose={() => setShowImageModal(false)}
        />
    );

    const skipLink = (
        <a
            href="#main"
            className="sr-only focus:not-sr-only focus:fixed focus:left-4 focus:top-4 focus:z-60 focus:rounded-md focus:bg-surface focus:px-4 focus:py-3 focus:font-semibold focus:shadow-lg"
        >
            {t('layout.skipToContent')}
        </a>
    );

    const menuButton = (
        <Button variant="ghost" size="icon" aria-label={t('layout.openMenu')} className="lg:hidden">
            <FontAwesomeIcon icon={faBars} className="text-lg" aria-hidden="true" />
        </Button>
    );

    /* ------------------------------------------------------------------
     * Panel (organizer): sidebar on lg+, top bar and left drawer below lg.
     * ------------------------------------------------------------------ */
    if (variant === 'panel') {
        return (
            <>
                {skipLink}
                {imageModal}

                <aside
                    data-tone="dark"
                    id={PANEL_SIDEBAR_ID}
                    data-collapsed={sidebarCollapsed ? 'true' : 'false'}
                    className={cn(
                        'fixed inset-y-0 left-0 z-30 hidden flex-col overflow-hidden whitespace-nowrap border-r border-border bg-surface text-foreground lg:flex',
                        'transition-[width] duration-200 ease-snappy motion-reduce:transition-none',
                        sidebarCollapsed ? SIDEBAR_WIDTH_CLASSES.collapsed : SIDEBAR_WIDTH_CLASSES.expanded,
                    )}
                >
                    <div className={cn('flex h-16 shrink-0 items-center', sidebarCollapsed ? 'justify-center' : 'px-5')}>
                        <Brand mark={sidebarCollapsed} />
                    </div>
                    <PanelNav
                        label={t('layout.mainNav')}
                        idPrefix="sidebar"
                        path={location.pathname}
                        collapsed={sidebarCollapsed}
                    />
                    {onToggleSidebar && (
                        <div
                            className={cn(
                                'flex shrink-0 border-t border-border p-3',
                                sidebarCollapsed ? 'justify-center' : 'justify-end',
                            )}
                        >
                            <Button
                                variant="ghost"
                                size="icon"
                                onClick={onToggleSidebar}
                                aria-expanded={!sidebarCollapsed}
                                aria-controls={PANEL_SIDEBAR_ID}
                                aria-label={sidebarCollapsed ? t('layout.expandSidebar') : t('layout.collapseSidebar')}
                                title={sidebarCollapsed ? t('layout.expandSidebar') : t('layout.collapseSidebar')}
                                className="text-muted-foreground hover:text-foreground"
                            >
                                <FontAwesomeIcon
                                    icon={sidebarCollapsed ? faAnglesRight : faAnglesLeft}
                                    aria-hidden="true"
                                />
                            </Button>
                        </div>
                    )}
                </aside>

                <header data-tone="dark" className="sticky top-0 z-30 flex h-16 items-center gap-2 border-b border-border bg-background/95 px-4 backdrop-blur-sm sm:px-6 lg:px-8">
                    <Drawer
                        open={drawerOpen}
                        onOpenChange={setDrawerOpen}
                        side="left"
                        navigatedRef={navigatedRef}
                        trigger={menuButton}
                    >
                        <div className="flex h-16 items-center justify-between border-b border-border px-4">
                            <Brand onNavigate={closeDrawerOnNavigate} />
                            <DrawerClose />
                        </div>
                        <PanelNav
                            label={t('layout.mobileNav')}
                            idPrefix="drawer"
                            path={location.pathname}
                            onNavigate={closeDrawerOnNavigate}
                        />
                    </Drawer>
                    <span className="lg:hidden">
                        <Brand compact />
                    </span>
                    <div className="ml-auto flex items-center gap-1">
                        <MenuLanguage />
                        {userMenu}
                    </div>
                </header>
            </>
        );
    }

    /* ------------------------------------------------------------------
     * Public (home, login, account): top header, right drawer below lg.
     * ------------------------------------------------------------------ */
    const publicLinkClasses = (active: boolean) =>
        cn(
            'inline-flex min-h-11 items-center rounded-md px-3 text-sm font-medium transition-colors duration-150',
            focusRing,
            active
                ? 'font-semibold text-foreground underline decoration-primary decoration-2 underline-offset-8'
                : 'text-muted-foreground hover:text-foreground',
        );

    return (
        <>
            {skipLink}
            {imageModal}
            <header data-tone="dark" className="sticky top-0 z-40 h-16 border-b border-border bg-background/90 backdrop-blur-md">
                <div className="mx-auto flex h-full w-full max-w-6xl items-center gap-2 px-4 sm:px-6 lg:px-8">
                    <Brand compact />

                    <nav aria-label={t('layout.mainNav')} className="ml-6 hidden lg:block">
                        <ul className="flex items-center gap-1">
                            {PUBLIC_NAV.map((item) => {
                                const active = isActive(item, location.pathname);
                                return (
                                    <li key={item.to}>
                                        <Link
                                            to={item.to}
                                            aria-current={active ? 'page' : undefined}
                                            className={publicLinkClasses(active)}
                                        >
                                            {t(item.labelKey)}
                                        </Link>
                                    </li>
                                );
                            })}
                        </ul>
                    </nav>

                    <div className="ml-auto flex items-center gap-1">
                        <div className="hidden items-center gap-1 lg:flex">
                            <MenuLanguage />
                            {userMenu}
                        </div>
                        <Button
                            asChild
                            variant="primary"
                            size="sm"
                            className="hidden sm:inline-flex"
                            leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}
                        >
                            <Link to="/campaigns/new">{t('layout.nav.newCampaign')}</Link>
                        </Button>

                        <Drawer
                            open={drawerOpen}
                            onOpenChange={setDrawerOpen}
                            side="right"
                            navigatedRef={navigatedRef}
                            trigger={menuButton}
                        >
                            <div className="flex h-16 items-center justify-between border-b border-border px-4">
                                <Brand onNavigate={closeDrawerOnNavigate} />
                                <DrawerClose />
                            </div>
                            <nav aria-label={t('layout.mobileNav')} className="flex-1 overflow-y-auto">
                                <ul className="divide-y divide-border">
                                    {[...PUBLIC_NAV, { to: '/campaigns/new', labelKey: 'layout.nav.newCampaign', icon: faPlus }].map((item) => {
                                        const active = isActive(item, location.pathname);
                                        return (
                                            <li key={item.to}>
                                                <Link
                                                    to={item.to}
                                                    onClick={closeDrawerOnNavigate}
                                                    aria-current={active ? 'page' : undefined}
                                                    className={cn(
                                                        'flex min-h-12 items-center gap-3 px-4 text-base font-semibold hover:bg-surface-2',
                                                        focusRing,
                                                        '-outline-offset-2',
                                                        active && 'border-l-4 border-accent bg-surface-2',
                                                    )}
                                                >
                                                    <FontAwesomeIcon icon={item.icon} className="w-5 text-center text-muted-foreground" aria-hidden="true" />
                                                    {t(item.labelKey)}
                                                </Link>
                                            </li>
                                        );
                                    })}
                                </ul>
                            </nav>
                            <div className="flex flex-col gap-4 border-t border-border p-4">
                                <LanguageSelect id="mobile-language" />
                                {session ? (
                                    <div className="flex flex-col gap-2">
                                        <div className="flex items-center gap-3">
                                            <Avatar name={session.name} src={userImage ?? undefined} />
                                            <span className="min-w-0 truncate font-semibold">{session.name}</span>
                                        </div>
                                        <Button
                                            variant="ghost"
                                            className="justify-start"
                                            leftIcon={<FontAwesomeIcon icon={faPen} aria-hidden="true" />}
                                            onClick={() => { closeDrawerOnNavigate(); navigate("/account/edit-account"); }}
                                        >
                                            {t('edit_account')}
                                        </Button>
                                        <Button
                                            variant="ghost"
                                            className="justify-start"
                                            leftIcon={<FontAwesomeIcon icon={faLock} aria-hidden="true" />}
                                            onClick={() => { closeDrawerOnNavigate(); navigate("/account/change-password"); }}
                                        >
                                            {t('change_password')}
                                        </Button>
                                        <Button
                                            variant="ghost"
                                            className="justify-start"
                                            leftIcon={<FontAwesomeIcon icon={faKey} aria-hidden="true" />}
                                            onClick={() => { closeDrawerOnNavigate(); navigate("/account/access-tokens"); }}
                                        >
                                            {t('access_tokens.menu')}
                                        </Button>
                                        <div className="my-1 h-px bg-border" role="separator" />
                                        <Button
                                            variant="ghost"
                                            className="justify-start text-danger hover:bg-danger-subtle"
                                            leftIcon={<FontAwesomeIcon icon={faRightFromBracket} aria-hidden="true" />}
                                            onClick={handleLogout}
                                        >
                                            {t('logout')}
                                        </Button>
                                    </div>
                                ) : (
                                    <Button
                                        asChild
                                        variant="outline"
                                        fullWidth
                                        leftIcon={<FontAwesomeIcon icon={faRightToBracket} aria-hidden="true" />}
                                    >
                                        <Link to="/account/login" onClick={closeDrawerOnNavigate}>{t('layout.signIn')}</Link>
                                    </Button>
                                )}
                            </div>
                        </Drawer>
                    </div>
                </div>
            </header>
        </>
    );
};

export default Header;
