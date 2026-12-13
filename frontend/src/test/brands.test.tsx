// T021 (US1, feature 014): "Marcas" — list (usage "X de N", limit, empty, failure, deletion with and
// without campaigns), form (validation, Instagram normalization, domain check, insert payload,
// BRAND_PROFILE_IN_USE with campaign links and undo, 404, limit, e-mail not confirmed) and the
// service error parsing.
import type { ReactNode } from 'react';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { toast } from 'sonner';
import BrandListPage from '../Pages/BrandListPage';
import BrandFormPage from '../Pages/BrandFormPage';
import { BrandProvider } from '../Contexts/BrandContext';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';
import BrandService, { BrandApiError } from '../Services/brandService';
import type { BrandInfo, BrandListResult, BrandNetworkInfo } from '../types/brand';
import type { AuthActionResult } from '../types/auth';

// react-i18next: real pt texts (nested keys, `_zero/_one/_other` plurals, {{x}} interpolation).
vi.mock('react-i18next', async () => {
  const { createElement, Fragment } = await import('react');
  const translations = (await import('../../public/locales/pt/translation.json')).default as Record<string, unknown>;
  const lookup = (key: string): string | undefined => {
    const value = key.split('.').reduce<unknown>(
      (node, part) => (node && typeof node === 'object' ? (node as Record<string, unknown>)[part] : undefined),
      translations,
    );
    return typeof value === 'string' ? value : undefined;
  };
  const t = (key: string, options?: Record<string, unknown>): string => {
    let template: string | undefined;
    if (options && typeof options.count === 'number') {
      const count = options.count;
      const suffix = count === 0 ? 'zero' : count === 1 ? 'one' : 'other';
      template = lookup(`${key}_${suffix}`) ?? (suffix === 'zero' ? lookup(`${key}_other`) : undefined);
    }
    template = template ?? lookup(key) ?? (typeof options?.defaultValue === 'string' ? options.defaultValue : key);
    return template.replace(/\{\{(\w+)\}\}/g, (match: string, name: string) =>
      (options && name in options ? String(options[name]) : match));
  };
  const i18n = { language: 'pt', resolvedLanguage: 'pt' };
  return {
    useTranslation: () => ({ t, i18n, ready: true }),
    Trans: ({ i18nKey }: { i18nKey: string; components?: Record<string, ReactNode> }) =>
      createElement(Fragment, null, t(i18nKey)),
  };
});

const serviceMock = vi.hoisted(() => ({
  list: vi.fn(),
  getById: vi.fn(),
  insert: vi.fn(),
  update: vi.fn(),
  delete: vi.fn(),
  networks: vi.fn(),
}));
vi.mock('../Services/brandService', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../Services/brandService')>()),
  brandService: serviceMock,
}));

const authMock = vi.hoisted(() => ({
  isAuthenticated: true,
  emailConfirmed: true,
  user: { userId: 1, name: 'Ana', email: 'ana@example.com', emailConfirmed: true as boolean | undefined },
  resendConfirmation: vi.fn(),
  loadProfile: vi.fn(),
}));
vi.mock('../hooks/useAuth', () => ({ useAuth: () => authMock, default: () => authMock }));

vi.mock('sonner', async (importOriginal) => ({
  ...(await importOriginal<typeof import('sonner')>()),
  toast: { success: vi.fn(), error: vi.fn(), info: vi.fn(), warning: vi.fn() },
}));

const brand = (overrides: Partial<BrandInfo>): BrandInfo => ({
  brandId: 1,
  name: 'Pontua',
  slug: 'pontua',
  logoImage: null,
  logoImageUrl: null,
  websiteUrl: null,
  contactEmail: null,
  showContactEmail: false,
  profiles: [],
  campaignCount: 0,
  createdAt: '2026-12-10T12:00:00',
  updatedAt: null,
  ...overrides,
});

const listResult = (brands: BrandInfo[], count = brands.length, max = 10): BrandListResult => ({
  sucesso: true, mensagem: null, erros: null, brands, count, max,
});

const NETWORKS: BrandNetworkInfo[] = [
  { network: 1, name: 'Instagram', domains: ['instagram.com'], entryTypes: [2, 52], contentUrlHasProfile: false },
  { network: 4, name: 'TikTok', domains: ['tiktok.com'], entryTypes: [9], contentUrlHasProfile: true },
  { network: 99, name: 'Link', domains: [], entryTypes: [], contentUrlHasProfile: false },
];

const ok: AuthActionResult = { sucesso: true, mensagem: null, erros: null, status: 200 };

const renderAt = (path: string) =>
  render(
    <MemoryRouter initialEntries={[path]}>
      <BrandProvider>
        <ConfirmProvider>
          <Routes>
            <Route path="/brands" element={<BrandListPage />} />
            <Route path="/brands/new" element={<BrandFormPage />} />
            <Route path="/brands/:brandId" element={<BrandFormPage />} />
            <Route path="/campaigns/new" element={<p>new campaign</p>} />
          </Routes>
        </ConfirmProvider>
      </BrandProvider>
    </MemoryRouter>,
  );

/** Opens a Radix dropdown from its trigger (keyboard: no pointer events in jsdom). */
const openMenu = async (user: ReturnType<typeof userEvent.setup>, name: string | RegExp) => {
  const trigger = screen.getByRole('button', { name });
  trigger.focus();
  await user.keyboard('{Enter}');
  return trigger;
};

beforeEach(() => {
  vi.clearAllMocks();
  authMock.isAuthenticated = true;
  authMock.emailConfirmed = true;
  authMock.user = { ...authMock.user, emailConfirmed: true };
  authMock.loadProfile.mockResolvedValue(ok);
  serviceMock.networks.mockResolvedValue({ sucesso: true, mensagem: null, erros: null, networks: NETWORKS });
  serviceMock.list.mockResolvedValue(listResult([]));
});

describe('BrandListPage', () => {
  const pontua = brand({
    brandId: 1,
    name: 'Pontua',
    websiteUrl: 'https://www.pontua.app',
    campaignCount: 3,
    profiles: [
      { network: 1, url: 'https://www.instagram.com/pontua/', label: null },
      { network: 99, url: 'https://apps.apple.com/app/id1', label: 'App Store' },
    ],
  });
  const padaria = brand({ brandId: 2, name: 'Padaria Sol', slug: 'padaria-sol' });

  it('lists the brands with site, campaigns, networks and the usage "X de N"', async () => {
    serviceMock.list.mockResolvedValue(listResult([pontua, padaria]));
    renderAt('/brands');

    expect(screen.getByRole('heading', { level: 1, name: 'Marcas' })).toBeInTheDocument();
    const card = (await screen.findByRole('article', { name: 'Pontua' }));
    expect(within(card).getByRole('link', { name: 'Pontua' })).toHaveAttribute('href', '/brands/1');
    expect(within(card).getByText('pontua.app')).toBeInTheDocument();
    expect(within(card).getByText('3 campanhas')).toBeInTheDocument();
    const networks = within(card).getByRole('list', { name: 'Redes de Pontua' });
    expect(networks).toHaveTextContent('Instagram');
    expect(networks).toHaveTextContent('Links extras (1)');
    expect(within(card).getByRole('link', { name: 'Editar Pontua' })).toHaveAttribute('href', '/brands/1');

    const other = screen.getByRole('article', { name: 'Padaria Sol' });
    expect(within(other).getByText('Sem site')).toBeInTheDocument();
    expect(within(other).getByText('Nenhuma campanha')).toBeInTheDocument();
    expect(within(other).getByText('Nenhuma rede cadastrada')).toBeInTheDocument();

    expect(document.getElementById('brand-usage')).toHaveTextContent('2 de 10 marcas');
    expect(screen.getByRole('link', { name: 'Nova marca' })).toHaveAttribute('href', '/brands/new');
    expect(document.title).toMatch(/^Marcas \| /);
  });

  it('at the limit keeps "Nova marca" focusable but aria-disabled, explained by the alert', async () => {
    const brands = Array.from({ length: 10 }, (_, index) => brand({ brandId: index + 1, name: `Marca ${index + 1}` }));
    serviceMock.list.mockResolvedValue(listResult(brands, 10, 10));
    renderAt('/brands');

    const button = await screen.findByRole('button', { name: 'Nova marca' });
    expect(button).toHaveAttribute('aria-disabled', 'true');
    expect(button).not.toBeDisabled();
    expect(button).toHaveAttribute('aria-describedby', 'brand-limit-note');
    // Feature 017: the limit is the plan's — "Limite de marcas" notice with "Ver planos".
    const note = document.getElementById('brand-limit-note');
    expect(note).toHaveTextContent('Seu plano permite 10 marcas. Faça upgrade para criar mais.');
    expect(within(note as HTMLElement).getByRole('link', { name: 'Ver planos' })).toHaveAttribute('href', '/account/plan');
    expect(screen.queryByRole('link', { name: 'Nova marca' })).not.toBeInTheDocument();
  });

  it('shows the empty state with the limit note', async () => {
    serviceMock.list.mockResolvedValue(listResult([], 0, 10));
    renderAt('/brands');

    expect(await screen.findByRole('heading', { level: 2, name: 'Cadastre sua primeira marca' })).toBeInTheDocument();
    expect(screen.getByText('Você pode ter até 10 marcas e criar quantas campanhas quiser em cada uma.')).toBeInTheDocument();
  });

  it('shows the load failure and retries', async () => {
    const user = userEvent.setup();
    serviceMock.list.mockRejectedValueOnce(new Error('offline')).mockResolvedValue(listResult([pontua]));
    renderAt('/brands');

    expect(await screen.findByText('Não foi possível carregar suas marcas.')).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Nova marca' })).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Tentar de novo' }));
    expect(await screen.findByRole('article', { name: 'Pontua' })).toBeInTheDocument();
  });

  it('a brand with campaigns opens an informative modal and is never deleted', async () => {
    const user = userEvent.setup();
    serviceMock.list.mockResolvedValue(listResult([pontua]));
    renderAt('/brands');
    await screen.findByRole('article', { name: 'Pontua' });

    await openMenu(user, 'Mais ações para Pontua');
    await user.click(await screen.findByRole('menuitem', { name: 'Excluir marca' }));

    const dialog = await screen.findByRole('dialog', { name: /Não é possível excluir Pontua/ });
    expect(dialog).toHaveTextContent('Esta marca tem 3 campanhas.');
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    await user.click(within(dialog).getByRole('button', { name: 'Entendi' }));
    expect(serviceMock.delete).not.toHaveBeenCalled();
  });

  it('deletes a brand without campaigns after the destructive confirmation', async () => {
    const user = userEvent.setup();
    serviceMock.list.mockResolvedValue(listResult([pontua, padaria]));
    serviceMock.delete.mockResolvedValue({ sucesso: true, mensagem: 'Marca excluída.', erros: [] });
    renderAt('/brands');
    await screen.findByRole('article', { name: 'Padaria Sol' });

    await openMenu(user, 'Mais ações para Padaria Sol');
    await user.click(await screen.findByRole('menuitem', { name: 'Excluir marca' }));
    const confirm = await screen.findByRole('alertdialog', { name: 'Excluir a marca Padaria Sol?' });
    await user.click(within(confirm).getByRole('button', { name: 'Excluir marca' }));

    await waitFor(() => expect(serviceMock.delete).toHaveBeenCalledWith(2));
    expect(toast.success).toHaveBeenCalledWith('Marca excluída.');
    await waitFor(() => expect(screen.queryByRole('article', { name: 'Padaria Sol' })).not.toBeInTheDocument());
    expect(document.getElementById('brand-usage')).toHaveTextContent('1 de 10 marcas');
  });

  it('BRAND_HAS_CAMPAIGNS (race with another tab): error toast and the list is reloaded', async () => {
    const user = userEvent.setup();
    serviceMock.list.mockResolvedValue(listResult([padaria]));
    serviceMock.delete.mockRejectedValue(new BrandApiError(409, 'A marca tem campanhas.', [], 'BRAND_HAS_CAMPAIGNS'));
    renderAt('/brands');
    await screen.findByRole('article', { name: 'Padaria Sol' });

    await openMenu(user, 'Mais ações para Padaria Sol');
    await user.click(await screen.findByRole('menuitem', { name: 'Excluir marca' }));
    const confirm = await screen.findByRole('alertdialog');
    await user.click(within(confirm).getByRole('button', { name: 'Excluir marca' }));

    await waitFor(() => expect(toast.error).toHaveBeenCalledWith('Esta marca tem campanhas e não pode ser excluída.'));
    await waitFor(() => expect(serviceMock.list).toHaveBeenCalledTimes(2));
  });
});

describe('BrandFormPage', () => {
  it('validates, normalizes the Instagram profile and the website, then creates the brand', async () => {
    const user = userEvent.setup();
    serviceMock.list.mockResolvedValue(listResult([], 0, 10));
    serviceMock.insert.mockResolvedValue({
      sucesso: true, mensagem: null, erros: null, brand: brand({ brandId: 7, name: 'Pontua' }),
    });
    renderAt('/brands/new');

    expect(await screen.findByRole('heading', { level: 1, name: 'Nova marca' })).toBeInTheDocument();
    await waitFor(() => expect(authMock.loadProfile).toHaveBeenCalled());

    // Empty name: field error, summary and focus on the field.
    await user.click(screen.getByRole('button', { name: 'Salvar marca' }));
    const name = screen.getByLabelText(/Nome da marca/);
    expect(name).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByText('Informe o nome da marca.')).toBeInTheDocument();
    expect(screen.getByText('Corrija os campos destacados para salvar.')).toBeInTheDocument();
    await waitFor(() => expect(name).toHaveFocus());
    expect(serviceMock.insert).not.toHaveBeenCalled();

    await user.type(name, 'Pontua');
    expect(name).not.toHaveAttribute('aria-invalid');

    await openMenu(user, /Adicionar perfil/);
    await user.click(await screen.findByRole('menuitem', { name: 'Instagram' }));
    const instagram = await screen.findByLabelText('Instagram');
    await waitFor(() => expect(instagram).toHaveFocus());
    await user.type(instagram, '@Pontua');
    await user.tab();
    expect(instagram).toHaveValue('https://www.instagram.com/pontua/');

    // Only the input: the section "Site e contato" is a region labelled by its title.
    const website = screen.getByRole('textbox', { name: /^Site \(opcional\)/ });
    await user.type(website, 'pontua.app');
    await user.tab();
    expect(website).toHaveValue('https://pontua.app');

    await user.click(screen.getByRole('button', { name: 'Salvar marca' }));

    await waitFor(() => expect(serviceMock.insert).toHaveBeenCalledWith({
      name: 'Pontua',
      logoImage: null,
      websiteUrl: 'https://pontua.app',
      contactEmail: null,
      showContactEmail: false,
      profiles: [{ network: 1, url: 'https://www.instagram.com/pontua/', label: null }],
    }));
    expect(toast.success).toHaveBeenCalledWith('Marca salva.');
    expect(await screen.findByRole('heading', { level: 1, name: 'Marcas' })).toBeInTheDocument();
  });

  it('refuses a profile from another network and an extra link without label', async () => {
    const user = userEvent.setup();
    serviceMock.list.mockResolvedValue(listResult([], 0, 10));
    renderAt('/brands/new');
    await screen.findByRole('heading', { level: 1, name: 'Nova marca' });

    await user.type(screen.getByLabelText(/Nome da marca/), 'Pontua');
    await openMenu(user, /Adicionar perfil/);
    await user.click(await screen.findByRole('menuitem', { name: 'TikTok' }));
    const tiktok = await screen.findByLabelText('TikTok');
    await user.type(tiktok, 'https://www.instagram.com/pontua');
    await user.tab();
    expect(await screen.findByText('Este endereço não é do TikTok. Use um link de tiktok.com.')).toBeInTheDocument();
    expect(tiktok).toHaveAttribute('aria-invalid', 'true');

    await user.click(screen.getByRole('button', { name: 'Adicionar link' }));
    await user.click(screen.getByRole('button', { name: 'Salvar marca' }));
    expect(await screen.findByText('Informe um rótulo (até 80 caracteres).')).toBeInTheDocument();
    expect(serviceMock.insert).not.toHaveBeenCalled();
  });

  it('disables "mostrar o e-mail" while the contact e-mail is empty', async () => {
    const user = userEvent.setup();
    serviceMock.list.mockResolvedValue(listResult([], 0, 10));
    renderAt('/brands/new');
    await screen.findByRole('heading', { level: 1, name: 'Nova marca' });

    const show = screen.getByRole('checkbox', { name: /Mostrar o e-mail/ });
    expect(show).toBeDisabled();
    expect(screen.getByText('Preencha o e-mail de contato para poder mostrá-lo.')).toBeInTheDocument();

    await user.type(screen.getByLabelText(/E-mail de contato/), 'contato@pontua.app');
    expect(show).toBeEnabled();
    expect(screen.getByText('Os participantes poderão ver e copiar este e-mail.')).toBeInTheDocument();
  });

  it('BRAND_PROFILE_IN_USE keeps the edit, lists the campaigns (new tab) and undoes the removal', async () => {
    const user = userEvent.setup();
    serviceMock.getById.mockResolvedValue({
      sucesso: true,
      mensagem: null,
      erros: null,
      brand: brand({
        brandId: 3,
        name: 'Pontua',
        campaignCount: 2,
        profiles: [{ network: 1, url: 'https://www.instagram.com/pontua/', label: null }],
      }),
    });
    serviceMock.update.mockRejectedValue(new BrandApiError(
      409, 'Perfil em uso.', ['12: Campanha de Natal'], 'BRAND_PROFILE_IN_USE',
      [{ campaignId: 12, title: 'Campanha de Natal' }],
    ));
    renderAt('/brands/3');

    expect(await screen.findByRole('heading', { level: 1, name: 'Editar marca' })).toBeInTheDocument();
    expect(screen.getByLabelText('Instagram')).toHaveValue('https://www.instagram.com/pontua/');

    await user.click(screen.getByRole('button', { name: 'Remover perfil de Instagram' }));
    expect(screen.queryByLabelText('Instagram')).not.toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Salvar marca' }));

    expect(await screen.findByText('Este perfil está em uso.')).toBeInTheDocument();
    expect(serviceMock.update).toHaveBeenCalledWith(expect.objectContaining({ brandId: 3, profiles: [] }));
    const link = screen.getByRole('link', { name: /Campanha de Natal/ });
    expect(link).toHaveAttribute('href', '/campaigns/12/edit');
    expect(link).toHaveAttribute('target', '_blank');
    expect(link).toHaveTextContent('(abre em nova aba)');

    await user.click(screen.getByRole('button', { name: 'Desfazer remoção' }));
    const restored = screen.getByLabelText('Instagram');
    expect(restored).toHaveValue('https://www.instagram.com/pontua/');
    await waitFor(() => expect(restored).toHaveFocus());
    expect(screen.queryByText('Este perfil está em uso.')).not.toBeInTheDocument();
  });

  it('shows "não existe" for a brand of another account (404)', async () => {
    serviceMock.getById.mockRejectedValue(new BrandApiError(404, 'Marca não encontrada.', [], 'BRAND_NOT_FOUND'));
    renderAt('/brands/99');

    expect(await screen.findByText('Esta marca não existe ou foi excluída.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Voltar para Marcas' })).toHaveAttribute('href', '/brands');
    expect(screen.queryByRole('button', { name: 'Salvar marca' })).not.toBeInTheDocument();
  });

  it('/brands/new at the limit shows the reason instead of the form', async () => {
    const brands = Array.from({ length: 10 }, (_, index) => brand({ brandId: index + 1 }));
    serviceMock.list.mockResolvedValue(listResult(brands, 10, 10));
    renderAt('/brands/new');

    expect(await screen.findByText('Seu plano permite 10 marcas. Faça upgrade para criar mais.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Ver planos' })).toHaveAttribute('href', '/account/plan');
    expect(screen.queryByRole('button', { name: 'Salvar marca' })).not.toBeInTheDocument();
  });

  it('/brands/new without a confirmed e-mail shows the shared notice with the brand texts', async () => {
    authMock.emailConfirmed = false;
    authMock.user = { ...authMock.user, emailConfirmed: false };
    renderAt('/brands/new');

    const notice = await screen.findByRole('region', { name: 'Confirme seu e-mail para cadastrar marcas' });
    expect(notice).toHaveTextContent('ana@example.com');
    expect(screen.getByRole('heading', { level: 1, name: 'Nova marca' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Já confirmei' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Voltar para Marcas' })).toHaveAttribute('href', '/brands');
    expect(screen.queryByRole('button', { name: 'Salvar marca' })).not.toBeInTheDocument();
  });
});

describe('brandService', () => {
  const failed = (status: number, body: object): Response => ({
    ok: false,
    status,
    statusText: 'Error',
    headers: new Headers({ 'Content-Type': 'application/json' }),
    json: async () => body,
    text: async () => JSON.stringify(body),
  }) as unknown as Response;

  afterEach(() => vi.restoreAllMocks());

  it('turns 409 BRAND_PROFILE_IN_USE into a BrandApiError with the campaigns', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(failed(409, {
      sucesso: false,
      mensagem: 'Perfil em uso.',
      code: 'BRAND_PROFILE_IN_USE',
      erros: ['12: Natal'],
      campaigns: [{ campaignId: 12, title: 'Natal' }],
    }));
    const service = new BrandService();

    const error = await service.update({
      brandId: 1, name: 'X', logoImage: null, websiteUrl: null, contactEmail: null, showContactEmail: false, profiles: [],
    }).catch((err: unknown) => err);

    expect(error).toBeInstanceOf(BrandApiError);
    expect(error).toMatchObject({ status: 409, code: 'BRAND_PROFILE_IN_USE', message: 'Perfil em uso.' });
    expect((error as BrandApiError).campaigns).toEqual([{ campaignId: 12, title: 'Natal' }]);
  });

  it('tolerates an empty list body', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValue({
      ok: true, status: 200, json: async () => ({}), text: async () => '{}',
    } as unknown as Response);

    const result = await new BrandService().list();

    // Feature 017: without `max` nothing is assumed about the plan limit (null).
    expect(result).toMatchObject({ sucesso: true, brands: [], count: 0, max: null });
  });
});
