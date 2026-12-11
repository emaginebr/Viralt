// T029 (feature 014, US2): the brand of the campaign in the builder (docs/design/brands.md §6–§8),
// on the public page / widget (§10) and in the campaign services (GraphQL brand block, REST body).
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import CampaignBuilderPage, { brandEntryErrorCode } from '../Pages/CampaignBuilderPage';
import BrandPicker, { type BrandPickerProps } from '../Pages/CampaignBuilderPage/steps/BrandPicker';
import AppearanceStep from '../Pages/CampaignBuilderPage/steps/AppearanceStep';
import ReviewStep from '../Pages/CampaignBuilderPage/steps/ReviewStep';
import {
  DEFAULT_APPEARANCE, DEFAULT_BASIC, DEFAULT_LOGIN, DEFAULT_SETTINGS,
} from '../Pages/CampaignBuilderPage/formState';
import BrandPublicCard from '../Components/CampaignPageView/BrandPublicCard';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';
import { campaignService } from '../Services/campaignService';
import { publicService } from '../Services/publicService';
import { ApiError } from '../Services/apiHelpers';
import { toCampaignBrand } from '../Services/brandTarget';
import { buildPreviewModel } from '../Services/campaignPreviewModel';
import type { CampaignBrandInfo } from '../types/brand';
import type { CampaignInsertInfo } from '../types/campaign';
import type { CampaignBuilderFormState } from '../types/campaignBuilder';
import { createBrandHookMock, makeBrand, type BrandHookMock } from './brandHookMock';

// react-i18next: t() returns the key.
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const mocks = vi.hoisted(() => ({
  campaign: { getCampaignById: vi.fn(), getCampaignFull: vi.fn(), insertCampaign: vi.fn(), updateCampaign: vi.fn() },
  prize: { listByCampaign: vi.fn(), getPrizeById: vi.fn(), insertPrize: vi.fn(), updatePrize: vi.fn(), deletePrize: vi.fn() },
  entry: {
    listEntryMethods: vi.fn(),
    insertEntryMethod: vi.fn(),
    updateEntryMethod: vi.fn(),
    reorderEntryMethods: vi.fn(),
    deleteEntryMethod: vi.fn(),
  },
  brand: { current: null as unknown },
}));

vi.mock('../hooks/useCampaign', () => ({ useCampaign: () => mocks.campaign }));
vi.mock('../hooks/usePrize', () => ({ usePrize: () => mocks.prize }));
vi.mock('../hooks/useCampaignEntry', () => ({ useCampaignEntry: () => mocks.entry }));
vi.mock('../hooks/useBrand', () => ({ useBrand: () => mocks.brand.current, default: () => mocks.brand.current }));
vi.mock('../hooks/useAuth', () => {
  const auth = {
    isAuthenticated: true,
    emailConfirmed: true,
    user: { userId: 1, name: 'Ana', email: 'ana@example.com', emailConfirmed: true },
    resendConfirmation: vi.fn(),
    loadProfile: vi.fn(async () => ({ sucesso: true, mensagem: null, erros: null, status: 200 })),
  };
  return { useAuth: () => auth, default: () => auth };
});

const PONTUA = makeBrand({ brandId: 1, name: 'Pontua', campaignCount: 3 });
const PADARIA = makeBrand({
  brandId: 2, name: 'Padaria Sol', slug: 'padaria-sol', websiteUrl: 'https://www.padariasol.com', profiles: [],
});

const setBrands = (mock: BrandHookMock) => { mocks.brand.current = mock; };

const renderBuilder = (path = '/campaigns/new') =>
  render(
    <MemoryRouter initialEntries={[path]}>
      <ConfirmProvider>
        <Routes>
          <Route path="/campaigns/new" element={<CampaignBuilderPage />} />
        </Routes>
      </ConfirmProvider>
    </MemoryRouter>,
  );

const brandRadio = (name: RegExp): HTMLInputElement =>
  screen.getByRole('radio', { name }) as HTMLInputElement;

describe('Builder: brand of the campaign (Básico)', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('auto-selects the only brand of a new campaign', () => {
    setBrands(createBrandHookMock([PONTUA]));
    renderBuilder();

    expect(screen.getByRole('group', { name: /campaignBuilder\.basic\.brand/ })).toBeInTheDocument();
    expect(brandRadio(/Pontua/)).toBeChecked();
  });

  it('preselects `?brandId=` among several brands', () => {
    setBrands(createBrandHookMock([PONTUA, PADARIA]));
    renderBuilder('/campaigns/new?brandId=2');

    expect(brandRadio(/Padaria Sol/)).toBeChecked();
    expect(brandRadio(/Pontua/)).not.toBeChecked();
  });

  it('with several brands none is chosen: leaving "Básico" shows the error and the review a pendency', async () => {
    setBrands(createBrandHookMock([PONTUA, PADARIA]));
    const user = userEvent.setup();
    renderBuilder();

    expect(brandRadio(/Pontua/)).not.toBeChecked();
    expect(brandRadio(/Padaria Sol/)).not.toBeChecked();

    await user.click(screen.getByRole('button', { name: 'campaignBuilder.nextStep' }));
    // Back to "Básico" through its tab.
    await user.click(screen.getAllByRole('tab')[0]);
    expect(screen.getAllByText('campaignBuilder.basic.brandRequired').length).toBeGreaterThan(0);

    // Choosing a brand clears it.
    await user.click(brandRadio(/Padaria Sol/));
    expect(screen.queryAllByText('campaignBuilder.basic.brandRequired')).toHaveLength(0);
  });

  it('the review lists "Escolha a marca" as the first pendency without a brand', async () => {
    setBrands(createBrandHookMock([PONTUA, PADARIA]));
    const user = userEvent.setup();
    renderBuilder();

    for (let i = 0; i < 6; i += 1) {
      await user.click(screen.getByRole('button', { name: 'campaignBuilder.nextStep' }));
    }
    const alert = screen.getByText('campaignBuilder.review.pendingTitle').closest('[role="alert"]') as HTMLElement;
    const pendings = within(alert).getAllByRole('button');
    expect(pendings[0]).toHaveAccessibleName('campaignBuilder.review.pending.brand');
    expect(screen.getByText('campaignBuilder.review.brandRequired')).toBeInTheDocument();
  }, 15000);

  it('maps the brand refusals of a task to its field', () => {
    expect(brandEntryErrorCode(new ApiError(400, 'x', null, 'BRAND_PROFILE_MISSING', null, 4))).toBe('brandProfileMissing');
    expect(brandEntryErrorCode(new ApiError(400, 'x', null, 'BRAND_PROFILE_MISSING', null, null))).toBe('brandSiteMissing');
    expect(brandEntryErrorCode(new ApiError(400, 'x', null, 'URL_NOT_FROM_BRAND'))).toBe('urlNotFromBrand');
    expect(brandEntryErrorCode(new ApiError(400, 'x', null, 'WRONG_CODE'))).toBeNull();
    expect(brandEntryErrorCode(new Error('x'))).toBeNull();
  });
});

describe('BrandPicker', () => {
  const props = (overrides: Partial<BrandPickerProps> = {}): BrandPickerProps => ({
    brands: [PONTUA, PADARIA],
    count: 2,
    max: 10,
    status: 'ready',
    value: null,
    onChange: vi.fn(),
    locked: false,
    selected: null,
    showError: false,
    refreshing: false,
    refreshedAt: 0,
    onRefresh: vi.fn(),
    ...overrides,
  });

  it('shows a card per brand (name, site, campaigns) and the shortcuts in a new tab', async () => {
    const onChange = vi.fn();
    const user = userEvent.setup();
    render(<BrandPicker {...props({ onChange })} />);

    const pontua = brandRadio(/Pontua/);
    expect(pontua).toHaveAccessibleName(/pontua\.com\.br · brands\.campaignCount/);
    await user.click(brandRadio(/Padaria Sol/));
    expect(onChange).toHaveBeenCalledWith(2);

    const newBrand = screen.getByRole('link', { name: /campaignBuilder\.basic\.brandNew/ });
    expect(newBrand).toHaveAttribute('href', '/brands/new?from=builder');
    expect(newBrand).toHaveAttribute('target', '_blank');
    expect(screen.getByRole('link', { name: /campaignBuilder\.basic\.brandManage/ })).toHaveAttribute('href', '/brands');
  });

  it('hides "Nova marca" at the brand limit and reloads on "Atualizar marcas"', async () => {
    const onRefresh = vi.fn();
    const user = userEvent.setup();
    render(<BrandPicker {...props({ count: 10, max: 10, onRefresh })} />);

    expect(screen.queryByRole('link', { name: /campaignBuilder\.basic\.brandNew/ })).not.toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'campaignBuilder.basic.brandRefresh' }));
    expect(onRefresh).toHaveBeenCalledTimes(1);
  });

  it('without brands shows the empty state with "Cadastrar marca" in a new tab', () => {
    render(<BrandPicker {...props({ brands: [], count: 0 })} />);

    expect(screen.getByText('campaignBuilder.basic.noBrands.title')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /campaignBuilder\.basic\.noBrands\.cta/ }))
      .toHaveAttribute('href', '/brands/new?from=builder');
    expect(screen.queryByRole('radio')).not.toBeInTheDocument();
  });

  it('locked (published / with participants): fixed brand, no choice', () => {
    const selected: CampaignBrandInfo = { brandId: 1, name: 'Pontua', logoImageUrl: null, websiteUrl: 'https://pontua.com.br' };
    render(<BrandPicker {...props({ value: 1, locked: true, selected })} />);

    expect(screen.queryByRole('radio')).not.toBeInTheDocument();
    expect(screen.getByText('Pontua')).toBeInTheDocument();
    expect(screen.getByText('campaignBuilder.basic.brandFixed')).toBeInTheDocument();
    expect(screen.getByText('campaignBuilder.basic.brandLocked')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /campaignBuilder\.basic\.brandEdit/ })).toHaveAttribute('href', '/brands/1?from=builder');
  });

  it('warns when the chosen brand lacks profiles used by tasks', () => {
    const selected: CampaignBrandInfo = { brandId: 2, name: 'Padaria Sol', logoImageUrl: null };
    render(<BrandPicker {...props({ value: 2, selected, missing: { networks: 'TikTok', count: 2 } })} />);
    expect(screen.getByText('campaignBuilder.basic.brandSwitchMissing')).toBeInTheDocument();
  });

  it('shows the load failure with "Tentar de novo"', () => {
    render(<BrandPicker {...props({ brands: [], status: 'error' })} />);
    expect(screen.getByText('campaignBuilder.basic.brandLoadFailed')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'brands.retry' })).toBeInTheDocument();
  });
});

describe('Aparência and Revisão with the brand', () => {
  const brand: CampaignBrandInfo = {
    brandId: 1, name: 'Pontua', logoImageUrl: 'https://cdn.example/brand-logo.png', websiteUrl: 'https://www.pontua.com.br',
  };

  it('Aparência shows the brand logo read-only, with "Alterar na marca" in a new tab (feature 015)', () => {
    const { container } = render(<AppearanceStep values={{ ...DEFAULT_APPEARANCE }} onChange={vi.fn()} brand={brand} />);

    expect(screen.getByRole('img', { name: 'campaignBuilder.appearance.brandLogoAlt' }))
      .toHaveAttribute('src', 'https://cdn.example/brand-logo.png');
    expect(screen.getByText('campaignBuilder.appearance.brandLogo')).toBeInTheDocument();
    const change = screen.getByRole('link', { name: /campaignBuilder\.appearance\.brandLogoChange/ });
    expect(change).toHaveAttribute('href', '/brands/1?from=builder');
    expect(change).toHaveAttribute('target', '_blank');
    expect(screen.queryByText('campaignBuilder.appearance.brandLogoMissing')).not.toBeInTheDocument();
    expect(container.querySelector('#campaign-logo-image')).toBeNull();
  });

  it('Aparência with a brand without logo: placeholder "Esta marca não tem logo" + "Adicionar logo na marca"', () => {
    render(<AppearanceStep values={{ ...DEFAULT_APPEARANCE }} onChange={vi.fn()} brand={{ ...brand, logoImageUrl: null }} />);

    const block = screen.getByTestId('brand-logo-block');
    expect(within(block).queryByRole('img')).not.toBeInTheDocument();
    expect(within(block).getByText('campaignBuilder.appearance.brandLogoMissing')).toBeInTheDocument();
    expect(within(block).getByText('campaignBuilder.appearance.brandLogoMissingHint')).toBeInTheDocument();
    expect(within(block).getByRole('link', { name: /campaignBuilder\.appearance\.brandLogoAdd/ }))
      .toHaveAttribute('href', '/brands/1?from=builder');
  });

  it('Aparência without a brand points to the Básico step', async () => {
    const onGoToBasic = vi.fn();
    const user = userEvent.setup();
    render(<AppearanceStep values={{ ...DEFAULT_APPEARANCE }} onChange={vi.fn()} brand={null} onGoToBasic={onGoToBasic} />);

    expect(screen.getByText('campaignBuilder.appearance.brandLogoNoBrand')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'campaignBuilder.entries.goToBasic' }));
    expect(onGoToBasic).toHaveBeenCalledTimes(1);
  });

  const form = (): CampaignBuilderFormState => ({
    basic: { ...DEFAULT_BASIC, brandId: 1, title: 'Café' },
    login: DEFAULT_LOGIN,
    appearance: DEFAULT_APPEARANCE,
    settings: DEFAULT_SETTINGS,
    entryItems: [],
    prizeItems: [],
  });

  it('Revisão shows the brand first; without it, "Obrigatória"', () => {
    const { rerender } = render(<ReviewStep form={form()} pendings={[]} onEdit={vi.fn()} brand={brand} />);
    expect(screen.getByText('campaignBuilder.review.brand')).toBeInTheDocument();
    expect(screen.getByText('Pontua')).toBeInTheDocument();
    expect(screen.getByText('pontua.com.br')).toBeInTheDocument();

    rerender(<ReviewStep form={form()} pendings={[]} onEdit={vi.fn()} brand={null} />);
    expect(screen.getByText('campaignBuilder.review.brandRequired')).toBeInTheDocument();
  });

  it('Revisão: the logo row shows the brand logo and "Alterar na marca" (feature 015)', () => {
    const { rerender } = render(<ReviewStep form={form()} pendings={[]} onEdit={vi.fn()} brand={brand} />);
    const row = screen.getByTestId('review-logo');
    expect(within(row).getByRole('img', { name: 'campaignBuilder.appearance.brandLogoAlt' }))
      .toHaveAttribute('src', 'https://cdn.example/brand-logo.png');
    expect(within(row).getByRole('link', { name: /campaignBuilder\.appearance\.brandLogoChange/ }))
      .toHaveAttribute('href', '/brands/1?from=builder');

    rerender(<ReviewStep form={form()} pendings={[]} onEdit={vi.fn()} brand={{ ...brand, logoImageUrl: null }} />);
    const empty = screen.getByTestId('review-logo');
    expect(within(empty).queryByRole('img')).not.toBeInTheDocument();
    expect(within(empty).getByText('campaignBuilder.appearance.brandLogoMissing')).toBeInTheDocument();
  });

  it('the preview always uses the brand logo (feature 015); a brand without logo → no logo', () => {
    const preview = buildPreviewModel(form(), null, { brand });
    expect(preview.campaign.logoImageUrl).toBe('https://cdn.example/brand-logo.png');
    expect(preview.campaign.logoImage).toBeNull();
    expect(preview.campaign.brand?.name).toBe('Pontua');
    expect(preview.campaign.brandId).toBe(1);

    // A saved campaign with a legacy logo: the brand logo wins (the legacy one is gone).
    const base = { ...buildPreviewModel(form(), null, { brand }).campaign, logoImage: 'campaigns/1/old.png', logoImageUrl: 'https://cdn.example/old.png' };
    expect(buildPreviewModel(form(), base, { brand }).campaign.logoImageUrl).toBe('https://cdn.example/brand-logo.png');

    const noLogo = buildPreviewModel(form(), null, { brand: { ...brand, logoImageUrl: null } });
    expect(noLogo.campaign.logoImageUrl).toBeNull();
    expect(noLogo.campaign.brand?.name).toBe('Pontua');
  });
});

describe('BrandPublicCard (public page and widget)', () => {
  const brand: CampaignBrandInfo = {
    brandId: 1,
    name: 'Pontua',
    logoImageUrl: null,
    websiteUrl: 'https://www.pontua.com.br',
    contactEmail: 'oi@pontua.com.br',
    profiles: [
      { network: 1, url: 'https://www.instagram.com/pontua/', label: null },
      { network: 99, url: 'https://apps.apple.com/app/pontua', label: 'App Store' },
    ],
  };

  it('page: "Quem promove", site, e-mail, network icons with a name and the extra links', () => {
    render(<BrandPublicCard brand={brand} />);

    expect(screen.getByText('public.brand.promotedBy')).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Pontua' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /^pontua\.com\.br/ })).toHaveAttribute('href', 'https://www.pontua.com.br');
    expect(screen.getByRole('link', { name: 'oi@pontua.com.br' })).toHaveAttribute('href', 'mailto:oi@pontua.com.br');
    const instagram = screen.getByRole('link', { name: 'public.brand.networkLink' });
    expect(instagram).toHaveAttribute('href', 'https://www.instagram.com/pontua/');
    expect(instagram).toHaveAttribute('target', '_blank');
    expect(screen.getByRole('link', { name: /App Store/ })).toHaveAttribute('href', 'https://apps.apple.com/app/pontua');
  });

  it('without the authorized e-mail, the e-mail is not shown', () => {
    render(<BrandPublicCard brand={{ ...brand, contactEmail: null }} />);
    expect(screen.queryByRole('link', { name: 'oi@pontua.com.br' })).not.toBeInTheDocument();
  });

  it('renders nothing without public data (or without brand)', () => {
    const { container, rerender } = render(<BrandPublicCard brand={{ brandId: 1, name: 'Pontua', logoImageUrl: null }} />);
    expect(container).toBeEmptyDOMElement();
    rerender(<BrandPublicCard brand={null} />);
    expect(container).toBeEmptyDOMElement();
  });

  it('widget: a strip named "Sobre {marca}" without the extra links', () => {
    render(<BrandPublicCard brand={brand} variant="widget" />);
    expect(screen.getByRole('region', { name: 'public.brand.sectionLabel' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'public.brand.networkLink' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: /App Store/ })).not.toBeInTheDocument();
  });
});

const jsonResponse = (payload: unknown): Response =>
  ({
    ok: true,
    status: 200,
    statusText: 'OK',
    headers: new Headers({ 'Content-Type': 'application/json' }),
    json: async () => payload,
    text: async () => JSON.stringify(payload),
  }) as unknown as Response;

describe('services: brand of the campaign', () => {
  let fetchMock: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  const lastBody = (): { query?: string } & Record<string, unknown> => {
    const [, init] = fetchMock.mock.calls[fetchMock.mock.calls.length - 1] as [string, RequestInit];
    return JSON.parse(init.body as string) as { query?: string } & Record<string, unknown>;
  };

  it('the panel GraphQL asks the brand block and useBrandProfile of the tasks', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      data: {
        campaignById: [{
          campaignId: 5,
          title: 'Café',
          entryType: 1,
          brandId: 1,
          brand: { brandId: 1, name: 'Pontua', logoImageUrl: null, websiteUrl: 'https://pontua.com.br', contactEmail: null, profiles: [] },
          campaignEntries: [
            { entryId: 1, entryType: 11, title: 'TikTok', entries: 1, daily: false, mandatory: false, unlockAfterPoints: 0, sortOrder: 0, targetUrl: 'https://www.tiktok.com/@pontua', icon: null, useBrandProfile: true },
          ],
        }],
      },
    }));

    const result = await campaignService.getById(5);

    const query = lastBody().query ?? '';
    expect(query).toMatch(/brand\s*\{[^}]*\bname\b[^}]*\bwebsiteUrl\b[^}]*\bcontactEmail\b[^}]*profiles\s*\{\s*network\s+url\s+label/);
    expect(query).toMatch(/\buseBrandProfile\b/);
    expect(result.campaign?.brand).toEqual({
      brandId: 1, name: 'Pontua', logoImageUrl: null, websiteUrl: 'https://pontua.com.br', contactEmail: null, profiles: [],
    });
    expect(result.entryMethods[0].useBrandProfile).toBe(true);
  });

  it('the REST body sends brandId and never the read-only brand / canChangeBrand', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ campaignId: 9, title: 'Café', entryType: '1', brandId: 2 }));
    const data = {
      title: 'Café',
      entryType: 1,
      brandId: 2,
      brand: { brandId: 2, name: 'Padaria Sol', logoImageUrl: null },
      canChangeBrand: true,
    } as unknown as CampaignInsertInfo;

    await campaignService.insert(data);

    const body = lastBody();
    expect(body.brandId).toBe(2);
    expect(body).not.toHaveProperty('brand');
    expect(body).not.toHaveProperty('canChangeBrand');
  });

  it('the public query asks the brand (public e-mail included) and maps it', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      data: {
        campaign: [{
          campaignId: 7,
          slug: 'cafe',
          title: 'Café',
          entryType: 1,
          brandId: 1,
          brand: {
            brandId: 1, name: 'Pontua', logoImageUrl: null, websiteUrl: 'https://pontua.com.br', contactEmail: 'oi@pontua.com.br',
            profiles: [{ network: 1, url: 'https://www.instagram.com/pontua/', label: null }],
          },
          prizes: [],
          campaignEntries: [],
        }],
      },
    }));

    const details = await publicService.getCampaignDetails('cafe');

    const query = lastBody().query ?? '';
    expect(query).toMatch(/brand\s*\{/);
    expect(query).toMatch(/\bcontactEmail\b/);
    expect(query).toMatch(/\buseBrandProfile\b/);
    expect(details?.campaign.brand).toMatchObject({
      name: 'Pontua',
      contactEmail: 'oi@pontua.com.br',
      profiles: [{ network: 1, url: 'https://www.instagram.com/pontua/', label: null }],
    });
  });

  it('toCampaignBrand: REST brand keeps only what came; absent → null', () => {
    expect(toCampaignBrand({ brandId: 3, name: 'X', logoImageUrl: '' })).toEqual({ brandId: 3, name: 'X', logoImageUrl: null });
    expect(toCampaignBrand(null)).toBeNull();
    expect(toCampaignBrand({ name: 'Y' }, 4)).toMatchObject({ brandId: 4, name: 'Y' });
  });
});
