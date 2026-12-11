// Collapsible organizer sidebar (lg+): toggle button, accessible names in the collapsed mode,
// brand mark, Layout padding and localStorage persistence.
import { Suspense, type ReactNode } from 'react';
import { act, render, renderHook, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import App from '../App';
import { saveSession } from '../Services/apiHelpers';
import {
  PANEL_SIDEBAR_ID,
  SIDEBAR_COLLAPSED_STORAGE_KEY,
  useSidebarCollapsed,
} from '../hooks/useSidebarCollapsed';

// fetch: every call resolves to an empty JSON object (same stub as routes.test.tsx).
vi.hoisted(() => {
  const emptyResponse = (): Response =>
    ({
      ok: true,
      status: 200,
      statusText: 'OK',
      headers: new Headers({ 'Content-Type': 'application/json' }),
      json: async () => ({}),
      text: async () => '{}',
      blob: async () => new Blob([]),
      clone: () => emptyResponse(),
    }) as unknown as Response;

  globalThis.fetch = (async () => emptyResponse()) as typeof fetch;
});

vi.mock('i18next-http-backend', () => ({
  default: {
    type: 'backend',
    init: (): void => undefined,
    read: (_language: string, _namespace: string, callback: (error: unknown, data: object) => void): void =>
      callback(null, {}),
  },
}));

// react-i18next: t() returns the key.
vi.mock('react-i18next', async () => {
  const { createElement, Fragment } = await import('react');
  const t = (key: string | string[]): string => (Array.isArray(key) ? key[0] : key);
  const i18n = {
    language: 'pt',
    resolvedLanguage: 'pt',
    languages: ['pt'],
    changeLanguage: () => Promise.resolve(t),
    on: (): void => undefined,
    off: (): void => undefined,
    exists: () => true,
  };
  return {
    useTranslation: () => ({ t, i18n, ready: true }),
    Trans: ({ i18nKey, children }: { i18nKey?: string; children?: ReactNode }) =>
      createElement(Fragment, null, i18nKey ?? children),
    I18nextProvider: ({ children }: { children?: ReactNode }) => createElement(Fragment, null, children),
    initReactI18next: { type: '3rdParty', init: (): void => undefined },
  };
});

const projectName = import.meta.env.VITE_PROJECT_NAME || 'Viralt';
const NAV_LABELS = ['layout.nav.dashboard', 'layout.nav.brands', 'layout.nav.campaigns', 'layout.nav.newCampaign', 'layout.nav.accessTokens'];
const GROUP_LABELS = ['layout.groups.campaigns', 'layout.groups.account'];

const signIn = (): void => {
  saveSession({
    token: 'jwt-test',
    expiresAt: new Date(Date.now() + 86400000).toISOString(),
    user: { userId: 1, name: 'Ana', email: 'ana@example.com' },
  });
};

const renderPanel = async () => {
  render(
    <MemoryRouter initialEntries={['/admin/dashboard']}>
      <Suspense fallback="loading...">
        <App />
      </Suspense>
    </MemoryRouter>,
  );
  await waitFor(() => expect(screen.queryByTestId('route-fallback')).not.toBeInTheDocument(), { timeout: 10000 });
  await act(async () => {
    await new Promise((resolve) => setTimeout(resolve, 0));
  });
  const sidebar = document.getElementById(PANEL_SIDEBAR_ID);
  if (!sidebar) throw new Error('sidebar not rendered');
  return sidebar;
};

/** Layout shell = parent of <main id="main">. */
const shell = (): HTMLElement => {
  const parent = document.getElementById('main')?.parentElement;
  if (!parent) throw new Error('layout shell not rendered');
  return parent;
};

describe('Collapsible panel sidebar', () => {
  beforeEach(() => {
    localStorage.clear();
    signIn();
  });

  it('starts expanded: full logo, visible labels, collapse button with aria-expanded="true"', async () => {
    const sidebar = await renderPanel();

    const button = within(sidebar).getByRole('button', { name: 'layout.collapseSidebar' });
    expect(button).toHaveAttribute('aria-expanded', 'true');
    expect(button).toHaveAttribute('aria-controls', PANEL_SIDEBAR_ID);

    expect(sidebar).toHaveClass('w-64');
    expect(shell()).toHaveClass('lg:pl-64');
    expect(within(sidebar).getByRole('img', { name: projectName }).getAttribute('src')).toMatch(/viralt-logo\.png$/);
    for (const group of GROUP_LABELS) {
      expect(within(sidebar).getByText(group)).not.toHaveClass('sr-only');
    }
  }, 20000);

  it('lists "Tokens de acesso" in the "Conta" group and marks it active on its page', async () => {
    const sidebar = await renderPanel();
    const nav = within(sidebar).getByRole('navigation', { name: 'layout.mainNav' });

    const accountList = within(nav).getByRole('list', { name: 'layout.groups.account' });
    const link = within(accountList).getByRole('link', { name: 'layout.nav.accessTokens' });
    expect(link).toHaveAttribute('href', '/account/access-tokens');
    expect(link).not.toHaveAttribute('aria-current');

    await userEvent.setup().click(link);
    await waitFor(() => expect(link).toHaveAttribute('aria-current', 'page'), { timeout: 10000 });
    // The page stays inside the panel shell (sidebar still rendered).
    expect(document.getElementById(PANEL_SIDEBAR_ID)).toBeInTheDocument();
    expect(within(nav).getByRole('link', { name: 'layout.nav.dashboard' })).not.toHaveAttribute('aria-current');
  }, 20000);

  it('lists "Marcas" in the "Campanhas" group before "Campanhas" and marks it active on /brands', async () => {
    const sidebar = await renderPanel();
    const nav = within(sidebar).getByRole('navigation', { name: 'layout.mainNav' });

    const campaignsList = within(nav).getByRole('list', { name: 'layout.groups.campaigns' });
    const labels = within(campaignsList).getAllByRole('link').map((item) => item.textContent);
    expect(labels).toEqual([
      'layout.nav.dashboard', 'layout.nav.brands', 'layout.nav.campaigns', 'layout.nav.newCampaign',
    ]);

    const link = within(campaignsList).getByRole('link', { name: 'layout.nav.brands' });
    expect(link).toHaveAttribute('href', '/brands');
    expect(link).not.toHaveAttribute('aria-current');

    await userEvent.setup().click(link);
    await waitFor(() => expect(link).toHaveAttribute('aria-current', 'page'), { timeout: 10000 });
    // The brands page is a panel page (sidebar still rendered) and "Campanhas" is not active.
    expect(document.getElementById(PANEL_SIDEBAR_ID)).toBeInTheDocument();
    expect(within(nav).getByRole('link', { name: 'layout.nav.campaigns' })).not.toHaveAttribute('aria-current');
  }, 20000);

  it('collapses to the mark + icons, keeps accessible names and persists the state', async () => {
    const user = userEvent.setup();
    const sidebar = await renderPanel();

    await user.click(within(sidebar).getByRole('button', { name: 'layout.collapseSidebar' }));

    const expandButton = within(sidebar).getByRole('button', { name: 'layout.expandSidebar' });
    expect(expandButton).toHaveAttribute('aria-expanded', 'false');
    expect(expandButton).toHaveAttribute('aria-controls', PANEL_SIDEBAR_ID);

    // Width and Layout padding use the same value.
    expect(sidebar).toHaveClass('w-18');
    expect(shell()).toHaveClass('lg:pl-18');
    expect(shell()).not.toHaveClass('lg:pl-64');

    // Only the "V" mark, still a named link to the home.
    const homeLink = within(sidebar).getByRole('link', { name: projectName });
    expect(homeLink).toHaveAttribute('href', '/');
    expect(within(sidebar).getByRole('img', { name: projectName }).getAttribute('src')).toMatch(/viralt-mark\.png$/);

    // Labels hidden visually, but every link keeps its name and a tooltip.
    const nav = within(sidebar).getByRole('navigation', { name: 'layout.mainNav' });
    for (const label of NAV_LABELS) {
      const link = within(nav).getByRole('link', { name: label });
      expect(link).toHaveAttribute('title', label);
      expect(within(link).getByText(label)).toHaveClass('sr-only');
    }
    expect(within(nav).getByRole('link', { name: 'layout.nav.dashboard' })).toHaveAttribute('aria-current', 'page');
    for (const group of GROUP_LABELS) {
      expect(within(sidebar).getByText(group)).toHaveClass('sr-only');
    }

    expect(localStorage.getItem(SIDEBAR_COLLAPSED_STORAGE_KEY)).toBe('true');

    await user.click(expandButton);
    expect(within(sidebar).getByRole('button', { name: 'layout.collapseSidebar' })).toHaveAttribute('aria-expanded', 'true');
    expect(localStorage.getItem(SIDEBAR_COLLAPSED_STORAGE_KEY)).toBe('false');
  }, 20000);

  it('restores the collapsed state from localStorage', async () => {
    localStorage.setItem(SIDEBAR_COLLAPSED_STORAGE_KEY, 'true');
    const sidebar = await renderPanel();

    expect(within(sidebar).getByRole('button', { name: 'layout.expandSidebar' })).toHaveAttribute('aria-expanded', 'false');
    expect(sidebar).toHaveClass('w-18');
    expect(shell()).toHaveClass('lg:pl-18');
    expect(within(sidebar).getByRole('img', { name: projectName }).getAttribute('src')).toMatch(/viralt-mark\.png$/);
  }, 20000);
});

describe('useSidebarCollapsed', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    localStorage.clear();
  });

  it('defaults to expanded when the storage throws', () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('blocked');
    });

    const { result } = renderHook(() => useSidebarCollapsed());
    expect(result.current.collapsed).toBe(false);

    act(() => result.current.toggle());
    expect(result.current.collapsed).toBe(true);
  });

  it('ignores unexpected stored values', () => {
    localStorage.setItem(SIDEBAR_COLLAPSED_STORAGE_KEY, 'yes');
    const { result } = renderHook(() => useSidebarCollapsed());
    expect(result.current.collapsed).toBe(false);
  });
});
