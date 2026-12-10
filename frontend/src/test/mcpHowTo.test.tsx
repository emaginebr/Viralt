// T028 (US2, feature 013): "Como usar" — blocks with the translated placeholder vs filled with the
// real token (creation step 2), tab switch, server address (with the origin fallback) and "Copiar"
// (clipboard, "Copiado", live announcement, fallback on failure).
import type { ReactNode } from 'react';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { toast } from 'sonner';
import McpHowTo, { McpClientTabs, buildMcpBlocks } from '../Pages/AccessTokenPage/McpHowTo';
import { LiveRegion, useLiveAnnouncer } from '../Pages/AccessTokenPage/CopyButton';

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

vi.mock('sonner', async (importOriginal) => ({
  ...(await importOriginal<typeof import('sonner')>()),
  toast: { success: vi.fn(), error: vi.fn(), info: vi.fn(), warning: vi.fn() },
}));

const URL_MCP = 'https://viralt.test/mcp';
const VALUE = 'vrt_pat_Ab3xQ9zLm2Np7Rt5Vw8Yb1Cd4Ef6Gh0Jk3Ln5Mp7Qr9St';
const PLACEHOLDER = 'SEU_TOKEN_AQUI';

/** Page-like harness: McpHowTo + its single live region. */
const PageHarness = ({ mcpUrl = URL_MCP, failed = false }: { mcpUrl?: string; failed?: boolean }) => {
  const { message, announce } = useLiveAnnouncer();
  return (
    <>
      <LiveRegion message={message} />
      <McpHowTo mcpUrl={mcpUrl} failed={failed} announce={announce} />
    </>
  );
};

const blockText = (name: string): string =>
  screen.getByRole('region', { name }).textContent ?? '';

const installClipboard = (writeText: (text: string) => Promise<void>): void => {
  Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true, writable: true });
};

beforeEach(() => {
  vi.clearAllMocks();
});

describe('buildMcpBlocks', () => {
  const blocks = buildMcpBlocks(URL_MCP, 'TOKEN', { url: 'Endereço', transport: 'Transporte', header: 'Cabeçalho' });

  it('builds the Claude Code command of the contract', () => {
    expect(blocks.claudeCode).toBe(
      `claude mcp add --transport http viralt ${URL_MCP} --header "Authorization: Bearer TOKEN"`,
    );
  });

  it('builds a valid Claude Desktop JSON with the header in the VIRALT_AUTH env variable', () => {
    const config = JSON.parse(blocks.claudeDesktop) as {
      mcpServers: { viralt: { command: string; args: string[]; env: Record<string, string> } };
    };
    expect(config.mcpServers.viralt.command).toBe('npx');
    expect(config.mcpServers.viralt.args).toEqual(['-y', 'mcp-remote', URL_MCP, '--header', 'Authorization:${VIRALT_AUTH}']);
    expect(config.mcpServers.viralt.env).toEqual({ VIRALT_AUTH: 'Bearer TOKEN' });
  });

  it('builds valid Cursor ("mcpServers") and VS Code ("servers" + type http) JSON', () => {
    expect(JSON.parse(blocks.cursor)).toEqual({
      mcpServers: { viralt: { url: URL_MCP, headers: { Authorization: 'Bearer TOKEN' } } },
    });
    expect(JSON.parse(blocks.vscode)).toEqual({
      servers: { viralt: { type: 'http', url: URL_MCP, headers: { Authorization: 'Bearer TOKEN' } } },
    });
  });

  it('builds the "Outro cliente" block with translated labels', () => {
    expect(blocks.other).toBe(
      `Endereço: ${URL_MCP}\nTransporte: Streamable HTTP\nCabeçalho: Authorization: Bearer TOKEN`,
    );
  });
});

describe('McpHowTo (page section)', () => {
  it('shows what MCP is, the 7 capabilities, 7 examples and 6 security tips', () => {
    render(<PageHarness />);
    expect(screen.getByRole('heading', { name: 'Como usar' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'O que é o MCP' })).toBeInTheDocument();
    expect(screen.getByText(/Campanhas: listar, criar/)).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Exemplos de pedidos' })).toBeInTheDocument();
    expect(screen.getByText('Liste minhas campanhas ativas e quantos participantes cada uma tem.')).toBeInTheDocument();
    expect(screen.getByText('Exporte em CSV os inscritos na newsletter da campanha Black Friday.')).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Cuidados de segurança' })).toBeInTheDocument();
    expect(screen.getByText(/Trocar a senha não revoga os tokens\./)).toBeInTheDocument();
  });

  it('shows the server address from settings', () => {
    render(<PageHarness />);
    expect(screen.getByLabelText('Endereço do servidor')).toHaveValue(URL_MCP);
  });

  it('falls back to {origin}/mcp when the address is empty, with the extra hint when settings failed', () => {
    render(<PageHarness mcpUrl="" failed />);
    expect(screen.getByLabelText('Endereço do servidor')).toHaveValue(`${window.location.origin}/mcp`);
    expect(screen.getByText(/Não foi possível confirmar o endereço/)).toBeInTheDocument();
  });

  it('blocks show the translated placeholder, never a token', () => {
    render(<PageHarness />);
    const text = blockText('Comando do Claude Code');
    expect(text).toBe(`claude mcp add --transport http viralt ${URL_MCP} --header "Authorization: Bearer ${PLACEHOLDER}"`);
    expect(screen.getByText(`Troque ${PLACEHOLDER} pelo valor do seu token.`)).toBeInTheDocument();
  });

  it('switches tabs: Claude Desktop, Cursor e VS Code, Outro cliente', async () => {
    const user = userEvent.setup();
    render(<PageHarness />);

    expect(screen.getByRole('tab', { name: 'Claude Code' })).toHaveAttribute('aria-selected', 'true');

    await user.click(screen.getByRole('tab', { name: 'Claude Desktop' }));
    expect(screen.getByRole('tab', { name: 'Claude Desktop' })).toHaveAttribute('aria-selected', 'true');
    const desktop = blockText('Configuração do Claude Desktop (claude_desktop_config.json)');
    expect(desktop).toContain('"mcp-remote"');
    expect(desktop).toContain('"Authorization:${VIRALT_AUTH}"');
    expect(desktop).toContain(`"VIRALT_AUTH": "Bearer ${PLACEHOLDER}"`);
    expect(screen.queryByRole('region', { name: 'Comando do Claude Code' })).not.toBeInTheDocument();

    await user.click(screen.getByRole('tab', { name: 'Cursor e VS Code' }));
    expect(blockText('Configuração do Cursor (.cursor/mcp.json)')).toContain('"mcpServers"');
    expect(blockText('Configuração do VS Code (.vscode/mcp.json)')).toContain('"type": "http"');

    await user.click(screen.getByRole('tab', { name: 'Outro cliente' }));
    expect(blockText('Dados de conexão')).toContain('Transporte: Streamable HTTP');
    expect(blockText('Dados de conexão')).toContain(`Cabeçalho: Authorization: Bearer ${PLACEHOLDER}`);
  });

  it('copies a block: clipboard gets the exact text, the button says "Copiado" and the live region announces', async () => {
    const user = userEvent.setup();
    const writeText = vi.fn((_text: string) => Promise.resolve());
    installClipboard(writeText);
    render(<PageHarness />);

    const button = screen.getByRole('button', { name: 'Copiar Comando do Claude Code' });
    await user.click(button);

    expect(writeText).toHaveBeenCalledWith(
      `claude mcp add --transport http viralt ${URL_MCP} --header "Authorization: Bearer ${PLACEHOLDER}"`,
    );
    expect(button).toHaveTextContent('Copiado');
    await waitFor(() => expect(screen.getByTestId('copy-live-region')).toHaveTextContent('Configuração copiada.'));
    expect(screen.getByTestId('copy-live-region')).toHaveAttribute('aria-live', 'polite');
  });

  it('copies the server address with its own announcement', async () => {
    const user = userEvent.setup();
    const writeText = vi.fn((_text: string) => Promise.resolve());
    installClipboard(writeText);
    render(<PageHarness />);

    await user.click(screen.getByRole('button', { name: 'Copiar endereço do servidor' }));

    expect(writeText).toHaveBeenCalledWith(URL_MCP);
    await waitFor(() => expect(screen.getByTestId('copy-live-region')).toHaveTextContent('Endereço copiado.'));
  });

  it('when copying fails, shows the error toast and announces it', async () => {
    const user = userEvent.setup();
    installClipboard(vi.fn((_text: string) => Promise.reject(new Error('denied'))));
    render(<PageHarness />);

    const button = screen.getByRole('button', { name: 'Copiar Comando do Claude Code' });
    await user.click(button);

    const failed = 'Não foi possível copiar. O texto foi selecionado: use Ctrl+C (ou Cmd+C).';
    await waitFor(() => expect(toast.error).toHaveBeenCalledWith(failed));
    expect(button).toHaveTextContent('Copiar');
    expect(button).not.toHaveTextContent('Copiado');
    await waitFor(() => expect(screen.getByTestId('copy-live-region')).toHaveTextContent(failed));
  });
});

describe('McpClientTabs (creation step 2)', () => {
  it('fills every block with the real token and says it goes back to the placeholder', async () => {
    const user = userEvent.setup();
    render(<McpClientTabs mcpUrl={URL_MCP} token={VALUE} announce={vi.fn()} />);

    const code = blockText('Comando do Claude Code');
    expect(code).toContain(`Authorization: Bearer ${VALUE}`);
    expect(code).not.toContain(PLACEHOLDER);
    expect(screen.getByText(/Estes blocos já trazem o seu token/)).toHaveTextContent(PLACEHOLDER);

    await user.click(screen.getByRole('tab', { name: 'Claude Desktop' }));
    expect(blockText('Configuração do Claude Desktop (claude_desktop_config.json)'))
      .toContain(`"VIRALT_AUTH": "Bearer ${VALUE}"`);

    await user.click(screen.getByRole('tab', { name: 'Cursor e VS Code' }));
    const panel = screen.getByRole('tabpanel');
    expect(within(panel).getAllByRole('region')).toHaveLength(2);
    expect(panel.textContent).not.toContain(PLACEHOLDER);
  });

  it('copies the filled block with the real token', async () => {
    const user = userEvent.setup();
    const writeText = vi.fn((_text: string) => Promise.resolve());
    installClipboard(writeText);
    const announce = vi.fn();
    render(<McpClientTabs mcpUrl={URL_MCP} token={VALUE} announce={announce} />);

    await user.click(screen.getByRole('button', { name: 'Copiar Comando do Claude Code' }));

    expect(writeText).toHaveBeenCalledWith(
      `claude mcp add --transport http viralt ${URL_MCP} --header "Authorization: Bearer ${VALUE}"`,
    );
    expect(announce).toHaveBeenCalledWith('Configuração copiada.');
  });
});
