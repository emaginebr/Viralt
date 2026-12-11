// T034 (feature 014, US3): tasks pointing to the brand — "Perfil da marca" × "Link de conteúdo"
// (docs/design/brands.md §9): catalog, local rules, payload, preview, service errors and the
// "Como pontuar" step fields.
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import EntriesStep from '../Pages/CampaignBuilderPage/steps/EntriesStep';
import {
  DEFAULT_APPEARANCE, DEFAULT_BASIC, DEFAULT_LOGIN, DEFAULT_SETTINGS, toEntryPayload,
} from '../Pages/CampaignBuilderPage/formState';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';
import {
  ENTRY_ACTION_TYPE, brandTargetMode, entryTypeBrandNetwork, supportsBrandProfile, usesBrandProfile,
} from '../Services/entryActionCatalog';
import { validateEntryMethod } from '../Services/entryMethodValidation';
import {
  brandTargetUrl, isContentUrlFromBrand, type EntryBrandContext, type EntryBrandState,
} from '../Services/brandTarget';
import { buildPreviewModel } from '../Services/campaignPreviewModel';
import { campaignEntryService } from '../Services/campaignEntryService';
import type { EntryMethodFormItem, EntryMethodInsertInfo } from '../types/campaignEntry';
import type { BrandInfo } from '../types/brand';
import { makeBrand, makeNetworks } from './brandHookMock';

// react-i18next: t() returns the key.
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const TIKTOK = 11;
const YOUTUBE = 10;
const NETWORKS = makeNetworks();

const BRAND: BrandInfo = makeBrand({
  brandId: 1,
  websiteUrl: 'https://www.pontua.com.br',
  profiles: [
    { network: 1, url: 'https://www.instagram.com/pontua/', label: null },
    { network: 4, url: 'https://www.tiktok.com/@pontua', label: null },
    { network: 99, url: 'https://apps.apple.com/app/pontua', label: 'App Store' },
  ],
});
const NO_TIKTOK: BrandInfo = makeBrand({ brandId: 1, profiles: [{ network: 1, url: 'https://www.instagram.com/pontua/', label: null }] });
const NO_SITE: BrandInfo = makeBrand({ brandId: 1, websiteUrl: null, profiles: [] });

const context = (brand: BrandInfo | null): EntryBrandContext => ({ brand, networks: NETWORKS });

const formItem = (entryType: number, overrides: Partial<EntryMethodFormItem> = {}): EntryMethodFormItem => ({
  key: `k-${entryType}`,
  entryType,
  title: 'Tarefa',
  entries: 1,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  targetUrl: '',
  ...overrides,
});

describe('catalog: brand target of each type', () => {
  it('groups the types (brands.md §9.1)', () => {
    expect(brandTargetMode(ENTRY_ACTION_TYPE.VISIT_PAGE)).toBe('site');
    expect(brandTargetMode(TIKTOK, NETWORKS)).toBe('network');
    expect(brandTargetMode(YOUTUBE)).toBe('network');
    expect(brandTargetMode(ENTRY_ACTION_TYPE.INSTAGRAM_FOLLOW)).toBe('forcedProfile');
    expect(brandTargetMode(ENTRY_ACTION_TYPE.INSTAGRAM_VISIT_PROFILE)).toBe('forcedProfile');
    expect(brandTargetMode(ENTRY_ACTION_TYPE.INSTAGRAM_LIKE)).toBe('instagramPost');
    expect(brandTargetMode(ENTRY_ACTION_TYPE.INSTAGRAM_PUBLISH_POST)).toBeNull();
    expect(brandTargetMode(21)).toBe('siteOrLink');
    expect(brandTargetMode(ENTRY_ACTION_TYPE.CREATE_YOUR_OWN)).toBe('siteOrLink');
    expect(brandTargetMode(ENTRY_ACTION_TYPE.BONUS_FORM_FIELD)).toBeNull();
  });

  it('the network comes from the catalog `entryTypes`, else from the static map', () => {
    expect(entryTypeBrandNetwork(TIKTOK, NETWORKS)).toBe(4);
    expect(entryTypeBrandNetwork(TIKTOK)).toBe(4);
    expect(entryTypeBrandNetwork(ENTRY_ACTION_TYPE.INSTAGRAM_LIKE)).toBe(1);
    expect(entryTypeBrandNetwork(ENTRY_ACTION_TYPE.VISIT_PAGE)).toBeNull();
  });

  it('"Perfil da marca" only for network, site and Instagram profile types', () => {
    expect(supportsBrandProfile(TIKTOK)).toBe(true);
    expect(supportsBrandProfile(ENTRY_ACTION_TYPE.VISIT_PAGE)).toBe(true);
    expect(supportsBrandProfile(ENTRY_ACTION_TYPE.INSTAGRAM_FOLLOW)).toBe(true);
    expect(supportsBrandProfile(ENTRY_ACTION_TYPE.INSTAGRAM_LIKE)).toBe(false);
    expect(supportsBrandProfile(21)).toBe(false);
    expect(usesBrandProfile({ entryType: 21, useBrandProfile: true })).toBe(false);
    expect(usesBrandProfile({ entryType: TIKTOK, useBrandProfile: true })).toBe(true);
  });

  it('resolves the URL of the task from the brand', () => {
    expect(brandTargetUrl(TIKTOK, BRAND, NETWORKS)).toBe('https://www.tiktok.com/@pontua');
    expect(brandTargetUrl(ENTRY_ACTION_TYPE.VISIT_PAGE, BRAND)).toBe('https://www.pontua.com.br');
    expect(brandTargetUrl(ENTRY_ACTION_TYPE.INSTAGRAM_FOLLOW, BRAND)).toBe('https://www.instagram.com/pontua/');
    expect(brandTargetUrl(TIKTOK, NO_TIKTOK, NETWORKS)).toBeNull();
  });
});

describe('local rules of the brand target', () => {
  it('"Perfil da marca" needs no link and asks for the profile in the brand', () => {
    expect(validateEntryMethod(formItem(TIKTOK, { useBrandProfile: true }), { brand: context(BRAND) })).toEqual({});
    expect(validateEntryMethod(formItem(TIKTOK, { useBrandProfile: true }), { brand: context(NO_TIKTOK) }))
      .toEqual({ targetUrl: 'brandProfileMissing' });
    expect(validateEntryMethod(formItem(ENTRY_ACTION_TYPE.VISIT_PAGE, { useBrandProfile: true }), { brand: context(NO_SITE) }))
      .toEqual({ targetUrl: 'brandSiteMissing' });
    expect(validateEntryMethod(formItem(ENTRY_ACTION_TYPE.INSTAGRAM_FOLLOW, { useBrandProfile: true }), { brand: context(BRAND) }))
      .toEqual({});
  });

  it('a content link must be of the brand profile / domain / site', () => {
    const tiktok = (url: string) => formItem(TIKTOK, { useBrandProfile: false, targetUrl: url });
    expect(validateEntryMethod(tiktok('https://www.tiktok.com/@pontua/video/1'), { brand: context(BRAND) })).toEqual({});
    expect(validateEntryMethod(tiktok('https://www.tiktok.com/@outra/video/1'), { brand: context(BRAND) }))
      .toEqual({ targetUrl: 'urlNotFromBrand' });
    // The server asks for the profile of the network also for a content link.
    expect(validateEntryMethod(tiktok('https://www.tiktok.com/@pontua/video/1'), { brand: context(NO_TIKTOK) }))
      .toEqual({ targetUrl: 'brandProfileMissing' });

    const site = (url: string) => formItem(ENTRY_ACTION_TYPE.VISIT_PAGE, { useBrandProfile: false, targetUrl: url });
    expect(validateEntryMethod(site('https://loja.pontua.com.br/promo'), { brand: context(BRAND) })).toEqual({});
    expect(validateEntryMethod(site('https://apps.apple.com/app/pontua'), { brand: context(BRAND) })).toEqual({});
    expect(validateEntryMethod(site('https://outrosite.com/'), { brand: context(BRAND) })).toEqual({ targetUrl: 'urlNotFromBrand' });
  });

  it('format errors win, and nothing about the brand is checked without its data', () => {
    expect(validateEntryMethod(formItem(TIKTOK, { targetUrl: 'nope' }), { brand: context(BRAND) }))
      .toEqual({ targetUrl: 'urlInvalid' });
    expect(validateEntryMethod(formItem(TIKTOK, { targetUrl: 'https://outrosite.com/' }))).toEqual({});
    expect(validateEntryMethod(formItem(TIKTOK, { useBrandProfile: true }), { brand: context(null) })).toEqual({});
    expect(isContentUrlFromBrand(YOUTUBE, 'https://youtu.be/abc', makeBrand({
      profiles: [{ network: 5, url: 'https://www.youtube.com/@pontua', label: null }],
    }), NETWORKS)).toBe(true);
  });
});

describe('payload and preview', () => {
  it('"Perfil da marca" sends no link; the other types never send the flag', () => {
    expect(toEntryPayload(formItem(TIKTOK, { useBrandProfile: true, targetUrl: 'https://old.example' }), 9, 0, ''))
      .toMatchObject({ useBrandProfile: true, targetUrl: null });
    expect(toEntryPayload(formItem(TIKTOK, { useBrandProfile: false, targetUrl: 'https://www.tiktok.com/@pontua/video/1' }), 9, 0, ''))
      .toMatchObject({ useBrandProfile: false, targetUrl: 'https://www.tiktok.com/@pontua/video/1' });
    expect(toEntryPayload(formItem(ENTRY_ACTION_TYPE.BONUS_FORM_FIELD, { useBrandProfile: true, entryLabel: 'Pergunta?' }), 9, 0, ''))
      .toMatchObject({ useBrandProfile: false });
  });

  it('the preview shows the link resolved from the brand', () => {
    const model = buildPreviewModel({
      basic: { ...DEFAULT_BASIC, brandId: 1, title: 'Café' },
      login: DEFAULT_LOGIN,
      appearance: DEFAULT_APPEARANCE,
      settings: DEFAULT_SETTINGS,
      entryItems: [
        formItem(TIKTOK, { useBrandProfile: true }),
        formItem(ENTRY_ACTION_TYPE.INSTAGRAM_FOLLOW, { key: 'ig', useBrandProfile: true }),
        formItem(YOUTUBE, { key: 'yt', useBrandProfile: true }),
      ],
      prizeItems: [],
    }, null, { brand: BRAND, networks: NETWORKS });

    expect(model.entryMethods.map((entry) => entry.url)).toEqual([
      'https://www.tiktok.com/@pontua',
      'https://www.instagram.com/pontua/',
      // Missing profile: no link (the preview is inert).
      null,
    ]);
  });
});

describe('campaignEntryService: brand refusals', () => {
  let fetchMock: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  const response = (status: number, payload: unknown): Response =>
    ({
      ok: status >= 200 && status < 300,
      status,
      statusText: status === 200 ? 'OK' : 'Bad Request',
      headers: new Headers({ 'Content-Type': 'application/json' }),
      json: async () => payload,
      text: async () => JSON.stringify(payload),
    }) as unknown as Response;

  const data: EntryMethodInsertInfo = {
    campaignId: 3, entryType: TIKTOK, title: 'TikTok', entries: 1, daily: false, mandatory: false,
    unlockAfterPoints: 0, sortOrder: 0, targetUrl: null, icon: null, useBrandProfile: true,
  };

  it('sends useBrandProfile and reads it back', async () => {
    fetchMock.mockResolvedValue(response(200, { ...data, entryId: 8, targetUrl: 'https://www.tiktok.com/@pontua' }));
    const result = await campaignEntryService.insert(data);

    const [, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(JSON.parse(init.body as string)).toMatchObject({ useBrandProfile: true, targetUrl: null });
    expect(result.entryMethod).toMatchObject({ useBrandProfile: true, targetUrl: 'https://www.tiktok.com/@pontua' });
  });

  it('BRAND_PROFILE_MISSING keeps the code and the network; URL_NOT_FROM_BRAND its code', async () => {
    fetchMock.mockResolvedValueOnce(response(400, {
      sucesso: false, mensagem: 'A marca não tem perfil de TikTok.', erros: [], code: 'BRAND_PROFILE_MISSING', network: 4,
    }));
    await expect(campaignEntryService.insert(data)).rejects.toMatchObject({ code: 'BRAND_PROFILE_MISSING', network: 4, status: 400 });

    fetchMock.mockResolvedValueOnce(response(400, {
      sucesso: false, mensagem: 'Link inválido', erros: ['targetUrl: o link não pertence à marca da campanha'], code: 'URL_NOT_FROM_BRAND',
    }));
    await expect(campaignEntryService.insert({ ...data, useBrandProfile: false })).rejects.toMatchObject({ code: 'URL_NOT_FROM_BRAND', network: null });
  });
});

describe('"Como pontuar" step with the brand', () => {
  const state = (brand: BrandInfo | null, overrides: Partial<EntryBrandState> = {}): EntryBrandState => ({
    brand, ready: true, networks: NETWORKS, onRefresh: vi.fn(), ...overrides,
  });

  const renderStep = (
    items: EntryMethodFormItem[],
    brandState: EntryBrandState,
    extra: { onChange?: (items: EntryMethodFormItem[]) => void; serverErrors?: Record<string, 'urlNotFromBrand'>; showAllErrors?: boolean } = {},
  ) => render(
    <MemoryRouter>
      <ConfirmProvider>
        <EntriesStep
          items={items}
          onChange={extra.onChange ?? vi.fn()}
          brand={brandState}
          serverErrors={extra.serverErrors}
          showAllErrors={extra.showAllErrors}
        />
      </ConfirmProvider>
    </MemoryRouter>,
  );

  const expand = async (user: ReturnType<typeof userEvent.setup>) => {
    await user.click(screen.getByRole('button', { name: 'campaignBuilder.entries.editNamed' }));
  };

  it('says where the links come from, with "Editar marca" in a new tab', () => {
    renderStep([], state(BRAND));
    expect(screen.getByText('campaignBuilder.entries.brandOrigin')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /campaignBuilder\.basic\.brandEdit/ })).toHaveAttribute('href', '/brands/1?from=builder');
  });

  it('without a brand, points to the Básico step', async () => {
    const onGoToBasic = vi.fn();
    const user = userEvent.setup();
    renderStep([], state(null, { onGoToBasic }));
    expect(screen.getByText('campaignBuilder.entries.noBrand')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'campaignBuilder.entries.goToBasic' }));
    expect(onGoToBasic).toHaveBeenCalledTimes(1);
  });

  it('"Perfil da marca": summary, resolved link read-only and the switch to "Link de conteúdo"', async () => {
    const onChange = vi.fn();
    const user = userEvent.setup();
    const item = formItem(TIKTOK, { useBrandProfile: true });
    renderStep([item], state(BRAND), { onChange });

    expect(screen.getByText(/campaignBuilder\.entries\.target\.summaryProfile/)).toBeInTheDocument();
    await expand(user);

    const group = screen.getByRole('group', { name: 'campaignBuilder.entries.target.legend' });
    expect(within(group).getByRole('radio', { name: /target\.brandProfile/ })).toBeChecked();
    expect(screen.getByRole('link', { name: /campaignBuilder\.entries\.target\.open/ }))
      .toHaveAttribute('href', 'https://www.tiktok.com/@pontua');
    expect(screen.queryByRole('textbox', { name: /campaignBuilder\.entries\.fields\.link/ })).not.toBeInTheDocument();

    await user.click(within(group).getByRole('radio', { name: /target\.contentLink/ }));
    expect(onChange).toHaveBeenCalledWith([{ ...item, useBrandProfile: false }]);
  });

  it('missing profile: warning with the shortcut to add it in the brand (new tab) and "Atualizar"', async () => {
    const onRefresh = vi.fn();
    const user = userEvent.setup();
    renderStep([formItem(TIKTOK, { useBrandProfile: true })], state(NO_TIKTOK, { onRefresh }));

    expect(screen.getAllByText('campaignBuilder.entries.target.summaryMissing').length).toBeGreaterThan(0);
    await expand(user);

    expect(screen.getByText('campaignBuilder.entries.target.missingProfile')).toBeInTheDocument();
    const add = screen.getByRole('link', { name: /campaignBuilder\.entries\.target\.addProfile/ });
    expect(add).toHaveAttribute('href', '/brands/1?from=builder&add=4');
    expect(add).toHaveAttribute('target', '_blank');
    await user.click(screen.getByRole('button', { name: 'campaignBuilder.entries.target.refresh' }));
    expect(onRefresh).toHaveBeenCalledTimes(1);
  });

  it('"Link de conteúdo": the URL input with the brand rule as hint', async () => {
    const user = userEvent.setup();
    renderStep([formItem(TIKTOK, { useBrandProfile: false, targetUrl: 'https://www.tiktok.com/@pontua/video/1' })], state(BRAND));
    await expand(user);

    expect(screen.getByRole('radio', { name: /target\.contentLink/ })).toBeChecked();
    expect(screen.getByDisplayValue('https://www.tiktok.com/@pontua/video/1')).toBeInTheDocument();
    expect(screen.getByText('campaignBuilder.entries.target.hintProfilePrefix')).toBeInTheDocument();
  });

  it('Instagram follow always uses the brand profile (no profile input)', async () => {
    const user = userEvent.setup();
    renderStep([formItem(ENTRY_ACTION_TYPE.INSTAGRAM_FOLLOW, { useBrandProfile: true })], state(BRAND));
    await expand(user);

    expect(screen.getByText('campaignBuilder.entries.target.instagramAlways')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /campaignBuilder\.entries\.target\.open/ }))
      .toHaveAttribute('href', 'https://www.instagram.com/pontua/');
    expect(screen.queryByRole('radio', { name: /target\.contentLink/ })).not.toBeInTheDocument();
    expect(screen.queryByPlaceholderText('campaignBuilder.entries.fields.igProfilePlaceholder')).not.toBeInTheDocument();
  });

  it('a server refusal (URL_NOT_FROM_BRAND) shows on the task link', () => {
    const item = formItem(TIKTOK, { useBrandProfile: false, targetUrl: 'https://www.tiktok.com/@pontua/video/1' });
    // With `showAllErrors`, a task with errors opens by itself (no "Editar" to click).
    renderStep([item], state(BRAND), { serverErrors: { [item.key]: 'urlNotFromBrand' }, showAllErrors: true });

    expect(screen.getByText('campaignBuilder.entries.hasErrors')).toBeInTheDocument();
    expect(screen.getAllByText(/campaignBuilder\.entries\.errors\.urlNotFromBrand/).length).toBeGreaterThan(0);
  });
});
