// T024 (US1, feature 013): "Tokens de acesso" page — list and status badges, creation shows the
// value once and drops it on close, API errors mapped by `code`, limit of 10 disables the button,
// revocation with confirmation.
import type { ReactNode } from 'react';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { toast } from 'sonner';
import pt from '../../public/locales/pt/translation.json';
import en from '../../public/locales/en/translation.json';
import es from '../../public/locales/es/translation.json';
import AccessTokenPage from '../Pages/AccessTokenPage';
import { AccessTokenProvider } from '../Contexts/AccessTokenContext';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';
import { ApiError } from '../Services/apiHelpers';
import { addDays, endOfDayIso, startOfDay } from '../Pages/AccessTokenPage/accessTokenFormat';
import type { AccessTokenInfo, AccessTokenListResult } from '../types/accessToken';

// react-i18next: real pt texts (nested keys + {{x}} interpolation); Trans drops the <b> tags.
vi.mock('react-i18next', async () => {
  const { createElement, Fragment } = await import('react');
  const translations = (await import('../../public/locales/pt/translation.json')).default as Record<string, unknown>;
  const lookup = (key: string): string => {
    const value = key.split('.').reduce<unknown>(
      (node, part) => (node && typeof node === 'object' ? (node as Record<string, unknown>)[part] : undefined),
      translations,
    );
    return typeof value === 'string' ? value : key;
  };
  const t = (key: string, options?: Record<string, unknown>): string =>
    lookup(key).replace(/\{\{(\w+)\}\}/g, (match: string, name: string) =>
      (options && name in options ? String(options[name]) : match));
  const i18n = { language: 'pt', resolvedLanguage: 'pt' };
  return {
    useTranslation: () => ({ t, i18n, ready: true }),
    Trans: ({ i18nKey }: { i18nKey: string; components?: Record<string, ReactNode> }) =>
      createElement(Fragment, null, t(i18nKey).replace(/<\/?b>/g, '')),
  };
});

const serviceMock = vi.hoisted(() => ({
  getSettings: vi.fn(),
  list: vi.fn(),
  insert: vi.fn(),
  revoke: vi.fn(),
}));
vi.mock('../Services/accessTokenService', () => ({
  accessTokenService: serviceMock,
  default: class AccessTokenServiceStub {},
}));

vi.mock('sonner', async (importOriginal) => ({
  ...(await importOriginal<typeof import('sonner')>()),
  toast: { success: vi.fn(), error: vi.fn(), info: vi.fn(), warning: vi.fn() },
}));

const VALUE = 'vrt_pat_Ab3xQ9zLm2Np7Rt5Vw8Yb1Cd4Ef6Gh0Jk3Ln5Mp7Qr9St';

const token = (overrides: Partial<AccessTokenInfo>): AccessTokenInfo => ({
  patId: 1,
  name: 'Claude no notebook',
  tokenPrefix: 'vrt_pat_Ab3x',
  createdAt: '2026-12-01T13:00:00',
  expiresAt: '2027-03-01T02:59:59',
  lastUsedAt: null,
  revokedAt: null,
  status: 'active',
  ...overrides,
});

const FOUR_TOKENS: AccessTokenInfo[] = [
  token({ patId: 1, name: 'Claude no notebook', status: 'active' }),
  token({ patId: 2, name: 'Cursor do trabalho', tokenPrefix: 'vrt_pat_Zz9y', status: 'expiring', lastUsedAt: '2026-12-08T10:00:00' }),
  token({ patId: 3, name: 'VS Code antigo', status: 'expired', expiresAt: '2026-11-20T02:59:59' }),
  token({ patId: 4, name: 'Vazou no print', status: 'revoked', revokedAt: '2026-11-20T10:00:00' }),
];

const listResult = (tokens: AccessTokenInfo[], activeCount: number): AccessTokenListResult => ({
  sucesso: true, mensagem: null, erros: null, tokens, activeCount, maxActive: 10,
});

const renderPage = () =>
  render(
    <MemoryRouter>
      <AccessTokenProvider>
        <ConfirmProvider>
          <AccessTokenPage />
        </ConfirmProvider>
      </AccessTokenProvider>
    </MemoryRouter>,
  );

/** Header "Criar token" button, once the list answered. */
const createButton = async (): Promise<HTMLElement> => {
  const button = await screen.findByRole('button', { name: 'Criar token' });
  await waitFor(() => expect(button).toBeEnabled());
  return button;
};

const openModal = async (user: ReturnType<typeof userEvent.setup>): Promise<HTMLElement> => {
  await user.click(await createButton());
  return screen.findByRole('dialog');
};

beforeEach(() => {
  vi.clearAllMocks();
  localStorage.clear();
  serviceMock.getSettings.mockResolvedValue({
    sucesso: true, mcpUrl: 'https://viralt.test/mcp', tokenPrefix: 'vrt_pat_', maxActive: 10, maxDays: 366,
  });
  serviceMock.list.mockResolvedValue(listResult(FOUR_TOKENS, 2));
});

describe('AccessTokenPage — list', () => {
  it('shows every token with its status badge (text), prefix and "Nunca usado"', async () => {
    renderPage();
    const table = await screen.findByRole('table');
    await within(table).findByText('Claude no notebook');

    const rows = within(table).getAllByRole('row');
    expect(rows).toHaveLength(5); // header + 4
    expect(within(table).getByText('Ativo')).toBeInTheDocument();
    expect(within(table).getByText('Expira em breve')).toBeInTheDocument();
    expect(within(table).getByText('Expirado')).toBeInTheDocument();
    expect(within(table).getByText('Revogado')).toBeInTheDocument();
    expect(within(table).getAllByText('Nunca usado').length).toBe(3);
    expect(within(table).getByText('Começa com vrt_pat_Zz9y')).toBeInTheDocument();
    expect(within(table).getByRole('rowheader', { name: 'Claude no notebook' })).toBeInTheDocument();

    // Revoke only for active/expiring.
    expect(within(table).getAllByRole('button', { name: /^Revogar o token/ })).toHaveLength(2);
    expect(within(table).getByRole('button', { name: 'Revogar o token Cursor do trabalho' })).toBeInTheDocument();
    expect(within(table).queryByRole('button', { name: 'Revogar o token VS Code antigo' })).not.toBeInTheDocument();

    expect(screen.getByText('2 de 10 ativos')).toBeInTheDocument();
    expect(await createButton()).toBeEnabled();
  });

  it('shows the empty state with "Criar primeiro token" and the counter at 0', async () => {
    serviceMock.list.mockResolvedValue(listResult([], 0));
    renderPage();

    expect(await screen.findByRole('heading', { name: 'Você ainda não tem tokens' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Criar primeiro token' })).toBeInTheDocument();
    expect(screen.getByText('0 de 10 ativos')).toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
  });

  it('shows the load failure with "Tentar de novo", which reloads the list', async () => {
    const user = userEvent.setup();
    serviceMock.list.mockRejectedValueOnce(new ApiError(500, 'boom'));
    renderPage();

    expect(await screen.findByText('Não foi possível carregar seus tokens.')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Tentar de novo' }));
    expect(await screen.findByRole('table')).toBeInTheDocument();
    expect(serviceMock.list).toHaveBeenCalledTimes(2);
  });

  it('with 10 active tokens disables "Criar token" and links it to the limit alert', async () => {
    const ten = Array.from({ length: 10 }, (_, index) => token({ patId: index + 1, name: `Token ${index + 1}` }));
    serviceMock.list.mockResolvedValue(listResult(ten, 10));
    renderPage();

    const limit = await screen.findByText('Limite de tokens ativos atingido');
    expect(limit).toBeInTheDocument();
    expect(screen.getByText('10 de 10 ativos')).toBeInTheDocument();
    const button = screen.getByRole('button', { name: 'Criar token' });
    expect(button).toBeDisabled();
    expect(button).toHaveAttribute('aria-describedby', 'tokens-limit');
    expect(document.getElementById('tokens-limit')).toHaveTextContent(/Você tem 10 tokens ativos/);
  });
});

describe('AccessTokenPage — creation', () => {
  it('shows the value once (step 2, filled blocks) and drops it when the modal closes', async () => {
    const user = userEvent.setup();
    renderPage();
    const dialog = await openModal(user);

    expect(within(dialog).getByRole('radio', { name: '90 dias' })).toBeChecked();
    await user.type(within(dialog).getByLabelText(/Nome do token/), '  Claude Desktop  ');

    const created = token({ patId: 9, name: 'Claude Desktop', createdAt: '2026-12-09T13:00:00' });
    serviceMock.insert.mockResolvedValue({ sucesso: true, mensagem: null, erros: null, token: created, value: VALUE });
    await user.click(within(dialog).getByRole('button', { name: 'Criar token' }));

    const expected = endOfDayIso(addDays(startOfDay(new Date()), 90));
    expect(serviceMock.insert).toHaveBeenCalledWith({ name: 'Claude Desktop', expiresAt: expected });
    expect(expected).toMatch(/Z$/);

    const field = await within(dialog).findByLabelText(/Seu token/);
    expect(field).toHaveValue(VALUE);
    expect(field).toHaveAttribute('readonly');
    expect(within(dialog).getByText('Este valor não será mostrado de novo')).toBeInTheDocument();
    expect(within(dialog).getByRole('heading', { name: 'Copie seu token' })).toBeInTheDocument();
    const block = within(dialog).getByRole('region', { name: 'Comando do Claude Code' });
    expect(block).toHaveTextContent(`Authorization: Bearer ${VALUE}`);
    expect(block).not.toHaveTextContent('SEU_TOKEN_AQUI');
    // Step 2 cannot be closed by Esc/X: only "Concluir".
    expect(within(dialog).getByRole('button', { name: 'Fechar' })).toBeDisabled();
    await user.keyboard('{Escape}');
    expect(screen.getByRole('dialog')).toBeInTheDocument();

    serviceMock.list.mockResolvedValue(listResult([created, ...FOUR_TOKENS], 3));
    await user.click(within(dialog).getByRole('button', { name: 'Concluir' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(screen.queryByDisplayValue(VALUE)).not.toBeInTheDocument();
    expect(document.body.textContent).not.toContain(VALUE);
    expect(JSON.stringify({ ...localStorage })).not.toContain(VALUE);
    // The page blocks keep the placeholder.
    expect(screen.getByRole('region', { name: 'Comando do Claude Code' })).toHaveTextContent('SEU_TOKEN_AQUI');
    await waitFor(() => expect(serviceMock.list).toHaveBeenCalledTimes(2));
    expect(await screen.findByText('3 de 10 ativos')).toBeInTheDocument();
    expect(toast.success).not.toHaveBeenCalled();
  });

  it('refuses an empty name on the client (NAME_REQUIRED) without calling the API', async () => {
    const user = userEvent.setup();
    renderPage();
    const dialog = await openModal(user);

    await user.type(within(dialog).getByLabelText(/Nome do token/), '   ');
    await user.click(within(dialog).getByRole('button', { name: 'Criar token' }));

    expect(within(dialog).getByText('Informe um nome para o token.')).toBeInTheDocument();
    expect(within(dialog).getByLabelText(/Nome do token/)).toHaveAttribute('aria-invalid', 'true');
    expect(within(dialog).getByLabelText(/Nome do token/)).toHaveFocus();
    expect(serviceMock.insert).not.toHaveBeenCalled();
  });

  it('refuses an invalid custom date on the client (EXPIRES_AT_INVALID)', async () => {
    const user = userEvent.setup();
    renderPage();
    const dialog = await openModal(user);

    await user.type(within(dialog).getByLabelText(/Nome do token/), 'Notebook');
    await user.click(within(dialog).getByRole('radio', { name: 'Data personalizada' }));
    const date = within(dialog).getByLabelText(/Data de expiração/);
    fireEvent.change(date, { target: { value: '' } });
    await user.click(within(dialog).getByRole('button', { name: 'Criar token' }));

    expect(within(dialog).getByText('Escolha uma data de expiração entre amanhã e daqui a 1 ano.')).toBeInTheDocument();
    expect(serviceMock.insert).not.toHaveBeenCalled();
  });

  it.each([
    ['NAME_REQUIRED', 'Informe um nome para o token.'],
    ['NAME_TOO_LONG', 'O nome pode ter no máximo 60 caracteres.'],
    ['EXPIRES_AT_INVALID', 'Escolha uma data de expiração entre amanhã e daqui a 1 ano.'],
    ['INTERACTIVE_SESSION_REQUIRED', 'Esta ação só pode ser feita pelo painel, com login normal.'],
  ])('maps the API code %s to its message', async (code, text) => {
    const user = userEvent.setup();
    renderPage();
    const dialog = await openModal(user);
    await user.type(within(dialog).getByLabelText(/Nome do token/), 'Notebook');

    serviceMock.insert.mockRejectedValue(new ApiError(code === 'INTERACTIVE_SESSION_REQUIRED' ? 403 : 400, 'x', null, code));
    await user.click(within(dialog).getByRole('button', { name: 'Criar token' }));

    expect(await within(dialog).findByText(text)).toBeInTheDocument();
  });

  it('TOO_MANY_TOKENS shows the alert, disables "Criar token" and reloads the list', async () => {
    const user = userEvent.setup();
    renderPage();
    const dialog = await openModal(user);
    await user.type(within(dialog).getByLabelText(/Nome do token/), 'Notebook');

    serviceMock.insert.mockRejectedValue(new ApiError(400, 'x', null, 'TOO_MANY_TOKENS'));
    await user.click(within(dialog).getByRole('button', { name: 'Criar token' }));

    const alert = await within(dialog).findByRole('alert');
    expect(alert).toHaveTextContent('Você já tem 10 tokens ativos. Revogue um token para criar outro.');
    expect(within(dialog).getByRole('button', { name: 'Criar token' })).toBeDisabled();
    await waitFor(() => expect(serviceMock.list).toHaveBeenCalledTimes(2));
  });

  it('403 PLAN_LIMIT_REACHED (no MCP in the plan) shows the plan notice and disables "Criar token"', async () => {
    const user = userEvent.setup();
    renderPage();
    const dialog = await openModal(user);
    await user.type(within(dialog).getByLabelText(/Nome do token/), 'Notebook');

    serviceMock.insert.mockRejectedValue(new ApiError(
      403, 'x', null, 'PLAN_LIMIT_REACHED', null, null, { limit: 'mcp', current: null, max: null, requiredPlan: 'business' },
    ));
    await user.click(within(dialog).getByRole('button', { name: 'Criar token' }));

    expect(await within(dialog).findByText('O MCP está disponível nos planos Business e Enterprise.')).toBeInTheDocument();
    await user.keyboard('{Escape}');
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(screen.getByText('Seus tokens ficam guardados e voltam a funcionar no upgrade, se ainda estiverem válidos.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Ver planos' })).toHaveAttribute('href', '/account/plan');
    const create = screen.getAllByRole('button', { name: 'Criar token' })[0];
    expect(create).toBeDisabled();
    expect(create).toHaveAttribute('aria-describedby', 'tokens-plan-note');
  });

  it('an unknown failure shows the generic message', async () => {
    const user = userEvent.setup();
    renderPage();
    const dialog = await openModal(user);
    await user.type(within(dialog).getByLabelText(/Nome do token/), 'Notebook');

    serviceMock.insert.mockRejectedValue(new Error('network'));
    await user.click(within(dialog).getByRole('button', { name: 'Criar token' }));

    expect(await within(dialog).findByText('Não foi possível criar o token. Tente de novo.')).toBeInTheDocument();
  });
});

describe('AccessTokenPage — revocation', () => {
  it('asks for confirmation, revokes, updates the row and the counter', async () => {
    const user = userEvent.setup();
    serviceMock.revoke.mockResolvedValue({ sucesso: true, mensagem: null, erros: null });
    renderPage();
    const table = await screen.findByRole('table');

    await user.click(await within(table).findByRole('button', { name: 'Revogar o token Claude no notebook' }));
    const confirmDialog = await screen.findByRole('alertdialog');
    expect(confirmDialog).toHaveTextContent('Revogar o token “Claude no notebook”?');
    await user.click(within(confirmDialog).getByRole('button', { name: 'Revogar token' }));

    expect(serviceMock.revoke).toHaveBeenCalledWith(1);
    await waitFor(() => expect(toast.success).toHaveBeenCalledWith('Token “Claude no notebook” revogado.'));
    const updated = screen.getByRole('table');
    expect(within(updated).getAllByText('Revogado')).toHaveLength(2);
    expect(within(updated).queryByRole('button', { name: 'Revogar o token Claude no notebook' })).not.toBeInTheDocument();
    expect(screen.getByText('1 de 10 ativos')).toBeInTheDocument();
  });

  it('does nothing when the confirmation is cancelled', async () => {
    const user = userEvent.setup();
    renderPage();
    const table = await screen.findByRole('table');

    await user.click(await within(table).findByRole('button', { name: 'Revogar o token Claude no notebook' }));
    const confirmDialog = await screen.findByRole('alertdialog');
    await user.click(within(confirmDialog).getByRole('button', { name: 'Cancelar' }));

    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(serviceMock.revoke).not.toHaveBeenCalled();
  });

  it('404 reloads the list and shows "não foi encontrado"', async () => {
    const user = userEvent.setup();
    serviceMock.revoke.mockRejectedValue(new ApiError(404, 'not found'));
    renderPage();
    const table = await screen.findByRole('table');

    await user.click(await within(table).findByRole('button', { name: 'Revogar o token Claude no notebook' }));
    await user.click(within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Revogar token' }));

    await waitFor(() =>
      expect(toast.error).toHaveBeenCalledWith('Este token não foi encontrado. A lista foi atualizada.'));
    await waitFor(() => expect(serviceMock.list).toHaveBeenCalledTimes(2));
  });
});

describe('access_tokens translations', () => {
  const keysOf = (node: unknown, prefix = ''): string[] =>
    node && typeof node === 'object'
      ? Object.entries(node as Record<string, unknown>).flatMap(([key, value]) => keysOf(value, `${prefix}${key}.`))
      : [prefix.slice(0, -1)];

  it('has the same keys in pt, en and es', () => {
    const ptKeys = keysOf(pt.access_tokens).sort();
    expect(ptKeys.length).toBeGreaterThan(100);
    expect(keysOf(en.access_tokens).sort()).toEqual(ptKeys);
    expect(keysOf(es.access_tokens).sort()).toEqual(ptKeys);
  });

  it('translates the placeholder per language', () => {
    expect(pt.access_tokens.how_to.placeholder).toBe('SEU_TOKEN_AQUI');
    expect(en.access_tokens.how_to.placeholder).toBe('YOUR_TOKEN_HERE');
    expect(es.access_tokens.how_to.placeholder).toBe('TU_TOKEN_AQUI');
  });
});
