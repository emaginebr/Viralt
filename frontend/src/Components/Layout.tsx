import { Suspense, useEffect, useRef } from "react";
import { Outlet, useLocation } from "react-router-dom";
import Header, { type HeaderVariant } from './Header';
import RouteFallback from './RouteFallback';
import PendingTeamInvites from './PendingTeamInvites';
import { cn } from './ui/cn';
import { useSidebarCollapsed } from '../hooks/useSidebarCollapsed';

/** Organizer routes get the panel shell (sidebar); the rest gets the public header. */
const PANEL_PREFIXES = ['/brands', '/campaigns', '/admin', '/team', '/account/access-tokens', '/account/plan'];

const getLayoutVariant =(path: string): HeaderVariant =>
  PANEL_PREFIXES.some((prefix) => path === prefix || path.startsWith(`${prefix}/`)) ? 'panel' : 'public';

/**
 * On route change, move focus to the new page's <h1> (or to <main>), so keyboard and screen-reader
 * users start at the content (docs/design/components.md §13). Skips the first render.
 * Rendered inside the page's Suspense boundary, so it runs only after the lazy page has committed.
 */
const RouteFocus = ({ pathname }: { pathname: string }): null => {
  const isFirst = useRef(true);

  useEffect(() => {
    if (isFirst.current) {
      isFirst.current = false;
      return undefined;
    }
    const frame = window.requestAnimationFrame(() => {
      const main = document.getElementById('main');
      const target = main?.querySelector<HTMLElement>('h1') ?? main;
      if (!target) return;
      if (!target.hasAttribute('tabindex')) target.setAttribute('tabindex', '-1');
      target.focus({ preventScroll: true });
    });
    return () => window.cancelAnimationFrame(frame);
  }, [pathname]);

  return null;
};

const Layout = () => {
  const { pathname } = useLocation();
  const variant = getLayoutVariant(pathname);
  const { collapsed: sidebarCollapsed, toggle: toggleSidebar } = useSidebarCollapsed();

  // Panel: left padding = sidebar width (SIDEBAR_WIDTH_CLASSES in Header.tsx), lg+ only.
  const shellClasses = variant === 'panel'
    ? cn(
      'min-h-dvh transition-[padding] duration-200 ease-snappy motion-reduce:transition-none',
      sidebarCollapsed ? 'lg:pl-18' : 'lg:pl-64',
    )
    : 'flex min-h-dvh flex-col';

  return (
    <div className={shellClasses}>
      <Header variant={variant} sidebarCollapsed={sidebarCollapsed} onToggleSidebar={toggleSidebar} />
      <main id="main" tabIndex={-1} className="flex-1 focus:outline-none">
        {/*
          Feature 016: the panel "Confirme seu e-mail" banner is gone. An unconfirmed account cannot
          open panel routes at all (RequireAuth → /account/confirm-email).
        */}
        {variant === 'panel' && <PendingTeamInvites />}
        <Suspense fallback={<RouteFallback inline />}>
          <Outlet />
          <RouteFocus pathname={pathname} />
        </Suspense>
      </main>
    </div>
  );
};

export default Layout;
