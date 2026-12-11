// T042: smoke test of every route declared in src/App.tsx.
// Renders the real App (real providers) inside a MemoryRouter, with the network and i18n mocked.
import { Suspense, type ReactNode } from 'react';
import { act, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import App from '../App';
import ScrollToTop from '../Components/ScrollToTop';
import { saveSession } from '../Services/apiHelpers';

// fetch (new services, GraphQL client, pages): every call resolves to an empty JSON object.
// Installed in vi.hoisted so it exists before any module captures the global.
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

// Translations are not loaded: the i18next backend is a no-op.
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

/** Every route of src/App.tsx (one concrete URL per route). */
const ROUTES = [
  '/',
  '/brands',
  '/brands/new',
  '/brands/1',
  '/brands/1?from=builder&add=4',
  '/campaigns',
  '/campaigns/new',
  '/campaigns/1',
  '/campaigns/1/edit',
  '/campaigns/1/participants',
  '/campaigns/1/submissions',
  '/campaigns/1/winners',
  '/account',
  '/account/login',
  '/account/new-account',
  '/account/edit-account',
  '/account/recovery-password',
  '/account/change-password',
  '/account/access-tokens',
  '/account/reset-password',
  '/account/reset-password?token=abc',
  '/account/confirm-email?code=abc',
  '/admin',
  '/admin/dashboard',
  '/team',
  '/invite/abc',
  '/c/abc',
  '/c/abc/confirm-email?code=abc',
  '/widget/abc',
  '/rota-inexistente',
];

/** Routes rendered without the Layout shell (no <main id="main">). */
const STANDALONE = ['/c/abc', '/c/abc/confirm-email?code=abc', '/widget/abc', '/rota-inexistente'];

/** Routes of the removed legacy screens (research R8): they must fall through to the 404 page. */
const REMOVED_ROUTES = [
  '/network',
  '/network/search',
  '/admin/network',
  '/admin/teams',
  '/admin/teams/2',
  '/admin/orders',
  '/admin/invoices',
  '/admin/products',
  '/admin/products/new',
  '/admin/products/1',
  '/admin/team-structure',
  '/admin/team-structure/new',
  '/admin/team-structure/1',
];

/** Organizer panel routes: behind RequireAuth, they need a session. */
const PROTECTED_ROUTES = [
  '/brands',
  '/brands/new',
  '/brands/1',
  '/brands/1?from=builder&add=4',
  '/campaigns',
  '/campaigns/new',
  '/campaigns/1',
  '/campaigns/1/edit',
  '/campaigns/1/participants',
  '/campaigns/1/submissions',
  '/campaigns/1/winners',
  '/admin',
  '/admin/dashboard',
  '/team',
  '/account/edit-account',
  '/account/change-password',
  '/account/access-tokens',
];

/** Stores a valid (non-expired) organizer session, as the login does. */
const signIn = (): void => {
  saveSession({
    token: 'jwt-test',
    expiresAt: new Date(Date.now() + 86400000).toISOString(),
    user: { userId: 1, name: 'Ana', email: 'ana@example.com' },
  });
};

/** Same tree as src/index.tsx, with MemoryRouter instead of BrowserRouter. */
const renderAt = (path: string) =>
  render(
    <MemoryRouter initialEntries={[path]}>
      <ScrollToTop />
      <Suspense fallback="loading...">
        <App />
      </Suspense>
    </MemoryRouter>,
  );

/** Lets the mocked requests resolve and the resulting re-renders run. */
const flush = () =>
  act(async () => {
    await new Promise((resolve) => setTimeout(resolve, 0));
  });

describe('App routes', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  // Routes are lazy (React.lazy): wait until every Suspense fallback is gone, i.e. the page chunk loaded.
  it.each(ROUTES)(
    'renders %s without throwing',
    async (path) => {
      const { container } = renderAt(path);

      await waitFor(() => expect(screen.queryByTestId('route-fallback')).not.toBeInTheDocument(), {
        timeout: 10000,
      });
      await flush();

      expect(container.firstChild).not.toBeNull();
      if (!STANDALONE.includes(path)) {
        expect(document.getElementById('main')).toBeInTheDocument();
      }
    },
    20000,
  );

  it.each(ROUTES.filter((path) => PROTECTED_ROUTES.includes(path)))(
    'renders %s with a session',
    async (path) => {
      signIn();
      renderAt(path);

      await waitFor(() => expect(screen.queryByTestId('route-fallback')).not.toBeInTheDocument(), {
        timeout: 10000,
      });
      await flush();

      expect(document.getElementById('main')).toBeInTheDocument();
      expect(screen.queryByRole('heading', { level: 1, name: 'account.login.title' })).not.toBeInTheDocument();
    },
    20000,
  );

  it.each(PROTECTED_ROUTES)(
    'redirects %s to the login without a session',
    async (path) => {
      renderAt(path);

      await waitFor(() => expect(screen.queryByTestId('route-fallback')).not.toBeInTheDocument(), {
        timeout: 10000,
      });
      await flush();

      expect(screen.getByRole('heading', { level: 1, name: 'account.login.title' })).toBeInTheDocument();
    },
    20000,
  );

  it('reset-password without ?token= shows the incomplete-link alert and no form', async () => {
    renderAt('/account/reset-password');

    await waitFor(() => expect(screen.queryByTestId('route-fallback')).not.toBeInTheDocument(), {
      timeout: 10000,
    });
    await flush();

    expect(screen.getByRole('heading', { level: 1, name: 'account.reset.title' })).toBeInTheDocument();
    expect(screen.getByText('account.reset.missingToken')).toBeInTheDocument();
    expect(screen.queryByLabelText(/account\.password\.newLabel/)).not.toBeInTheDocument();
  }, 20000);

  it('reset-password with ?token= shows the new password form', async () => {
    renderAt('/account/reset-password?token=abc');

    await waitFor(() => expect(screen.queryByTestId('route-fallback')).not.toBeInTheDocument(), {
      timeout: 10000,
    });
    await flush();

    expect(screen.getByLabelText(/account\.password\.newLabel/)).toBeInTheDocument();
    expect(screen.getByLabelText(/account\.password\.confirmLabel/)).toBeInTheDocument();
  }, 20000);

  it.each(REMOVED_ROUTES)(
    'renders the 404 page for the removed route %s',
    async (path) => {
      renderAt(path);

      await waitFor(() => expect(screen.queryByTestId('route-fallback')).not.toBeInTheDocument(), {
        timeout: 10000,
      });
      await flush();

      expect(screen.getByRole('heading', { level: 1, name: '404' })).toBeInTheDocument();
      expect(screen.getByText('error404_message')).toBeInTheDocument();
      // The 404 page is standalone: no panel shell (sidebar navigation) around it.
      expect(screen.queryByRole('navigation', { name: 'layout.mainNav' })).not.toBeInTheDocument();
    },
    20000,
  );
});
