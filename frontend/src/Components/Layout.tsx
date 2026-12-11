import { Suspense, useEffect, useRef } from "react";
import { Outlet, useLocation } from "react-router-dom";
import Header, { type HeaderVariant } from './Header';
import RouteFallback from './RouteFallback';
import EmailConfirmationBanner from './EmailConfirmationBanner';
import { cn } from './ui/cn';
import { useSidebarCollapsed } from '../hooks/useSidebarCollapsed';

/** Organizer routes get the panel shell (sidebar); the rest gets the public header. */
const PANEL_PREFIXES = ['/brands', '/campaigns', '/admin', '/account/access-tokens'];

/**
 * New campaign / new brand: both need a confirmed e-mail and render the "Confirme seu e-mail"
 * notice themselves (EmailRequiredNotice), so the panel banner is not repeated above them.
 */
const NEW_CAMPAIGN_PATH = /^\/(campaigns|brands)\/new\/?$/;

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
        {/* `/campaigns/new` shows its own notice (creating a campaign needs a confirmed e-mail). */}
        {variant === 'panel' && !NEW_CAMPAIGN_PATH.test(pathname) && (
          // Feature 010 (components.md §35.3): above the page h1 while the e-mail is not confirmed.
          // Same width and padding as PageContainer; empty (hidden) once the e-mail is confirmed.
          <div className="mx-auto w-full max-w-7xl px-4 pt-6 empty:hidden sm:px-6 lg:px-8 lg:pt-8">
            <EmailConfirmationBanner />
          </div>
        )}
        <Suspense fallback={<RouteFallback inline />}>
          <Outlet />
          <RouteFocus pathname={pathname} />
        </Suspense>
      </main>
    </div>
  );
};

export default Layout;
