// T044 (US3): campaign builder in 7 steps, optional steps and the review pendencies.
import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import CampaignBuilderPage from '../Pages/CampaignBuilderPage';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';
import { getReviewPendings, imageKeyOf, toImageValue, DEFAULT_BASIC } from '../Pages/CampaignBuilderPage/formState';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import type { CampaignImageUpload } from '../types/image';
import type { PrizeFormItem } from '../types/campaignBuilder';

// react-i18next: t() returns the key.
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

// The builder's data hooks: no request is made while the steps are filled in.
const mocks = vi.hoisted(() => ({
  campaign: {
    getCampaignById: vi.fn(),
    insertCampaign: vi.fn(),
    updateCampaign: vi.fn(),
  },
  prize: {
    loadPrizesByCampaign: vi.fn(),
    prizes: [] as never[],
    insertPrize: vi.fn(),
    updatePrize: vi.fn(),
    deletePrize: vi.fn(),
  },
  entry: {
    insertEntryMethod: vi.fn(),
    updateEntryMethod: vi.fn(),
    reorderEntryMethods: vi.fn(),
    deleteEntryMethod: vi.fn(),
  },
  // Default upload of ImageUpload (POST api/Image/campaign): never reaches the network here.
  upload: vi.fn(),
}));

vi.mock('../Services/imageService', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../Services/imageService')>()),
  uploadCampaignImage: mocks.upload,
}));

vi.mock('../hooks/useCampaign', () => ({ useCampaign: () => mocks.campaign }));
vi.mock('../hooks/usePrize', () => ({ usePrize: () => mocks.prize }));
vi.mock('../hooks/useCampaignEntry', () => ({ useCampaignEntry: () => mocks.entry }));
// Organizer with a confirmed e-mail: `/campaigns/new` shows the builder (stable object, one GET /me).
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
// Feature 014: one brand without logo (auto-selected on a new campaign), stable object.
vi.mock('../hooks/useBrand', async () => {
  const { createBrandHookMock } = await import('./brandHookMock');
  const brand = createBrandHookMock();
  return { useBrand: () => brand, default: () => brand };
});

const STEPS = ['basic', 'entries', 'prizes', 'login', 'appearance', 'settings', 'review'];
const OPTIONAL = ['login', 'appearance', 'settings'];

const renderBuilder = () =>
  render(
    <MemoryRouter initialEntries={['/campaigns/new']}>
      <ConfirmProvider>
        <Routes>
          <Route path="/campaigns/new" element={<CampaignBuilderPage />} />
        </Routes>
      </ConfirmProvider>
    </MemoryRouter>,
  );

/** Step id shown by a tab (its label is the i18n key `campaignBuilder.steps.<id>`). */
const stepOf = (tab: HTMLElement): string | undefined =>
  STEPS.find((id) => tab.textContent?.includes(`campaignBuilder.steps.${id}`));

const selectedStep = (): string | undefined =>
  stepOf(screen.getAllByRole('tab').find((tab) => tab.getAttribute('aria-selected') === 'true')!);

describe('CampaignBuilderPage steps', () => {
  it('shows the 7 steps in order', () => {
    renderBuilder();
    expect(screen.getAllByRole('tab').map(stepOf)).toEqual(STEPS);
    expect(selectedStep()).toBe('basic');
  });

  it('marks login, appearance and settings as optional (part of the accessible name)', () => {
    renderBuilder();
    for (const tab of screen.getAllByRole('tab')) {
      const id = stepOf(tab)!;
      if (OPTIONAL.includes(id)) {
        expect(tab).toHaveAccessibleName(/campaignBuilder\.optional/);
      } else {
        expect(tab).not.toHaveAccessibleName(/campaignBuilder\.optional/);
      }
    }
  });

  it('"Próximo" is never blocked: an empty campaign reaches the review, which lists the pendencies', async () => {
    const user = userEvent.setup();
    renderBuilder();

    for (const expected of STEPS.slice(1)) {
      await user.click(screen.getByRole('button', { name: 'campaignBuilder.nextStep' }));
      expect(selectedStep()).toBe(expected);
    }

    const pendings = screen.getByRole('alert');
    expect(within(pendings).getByText('campaignBuilder.review.pendingTitle')).toBeInTheDocument();
    expect(within(pendings).getByRole('button', { name: 'campaignBuilder.review.pending.title' })).toBeInTheDocument();
    expect(within(pendings).getByRole('button', { name: 'campaignBuilder.review.pending.prizesMissing' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'campaignBuilder.publish' })).toBeDisabled();

    // Each pendency is a link to the step that fixes it.
    await user.click(within(pendings).getByRole('button', { name: 'campaignBuilder.review.pending.entriesMissing' }));
    await waitFor(() => expect(selectedStep()).toBe('entries'));
    expect(screen.getByRole('button', { name: 'campaignBuilder.entries.add' })).toBeInTheDocument();
    // Walks the 7 steps: under the full suite's load it can pass the 5 s default.
  }, 15000);

  it('the review has one summary per step, each with "Editar"', async () => {
    const user = userEvent.setup();
    renderBuilder();
    for (let i = 1; i < STEPS.length; i += 1) {
      await user.click(screen.getByRole('button', { name: 'campaignBuilder.nextStep' }));
    }

    const editButtons = screen.getAllByRole('button', { name: 'campaignBuilder.review.editNamed' });
    expect(editButtons).toHaveLength(6);

    await user.click(editButtons[3]);
    await waitFor(() => expect(selectedStep()).toBe('login'));
  });

  it('login step: name and e-mail required by default, no e-mail verification', async () => {
    const user = userEvent.setup();
    renderBuilder();
    for (let i = 0; i < 3; i += 1) {
      await user.click(screen.getByRole('button', { name: 'campaignBuilder.nextStep' }));
    }
    expect(selectedStep()).toBe('login');

    expect(screen.getByRole('checkbox', { name: /campaignBuilder\.login\.nameRequired/ })).toBeChecked();
    expect(screen.getByRole('checkbox', { name: /campaignBuilder\.login\.emailRequired/ })).toBeChecked();
    expect(screen.getByRole('checkbox', { name: /campaignBuilder\.login\.phoneRequired/ })).not.toBeChecked();
    expect(screen.getByRole('checkbox', { name: /campaignBuilder\.settings\.requireEmailVerification/ })).not.toBeChecked();
    expect(screen.getByText('campaignBuilder.login.optionalNote')).toBeInTheDocument();

    // The verification moved out of "Configurações".
    for (let i = 0; i < 2; i += 1) {
      await user.click(screen.getByRole('button', { name: 'campaignBuilder.nextStep' }));
    }
    expect(selectedStep()).toBe('settings');
    expect(screen.queryByRole('checkbox', { name: /requireEmailVerification/ })).not.toBeInTheDocument();
  });

  it('shows the "Ver preview" button in the step footer in the narrow band (container < 896 px)', () => {
    renderBuilder();
    expect(screen.getByRole('button', { name: 'campaignBuilder.preview.open' })).toBeInTheDocument();
  });
});

// T031 (feature 007): image fields by upload, no URL field, and saving blocked during an upload.
describe('CampaignBuilderPage image fields', () => {
  const KEY = 'campaigns/7/0123456789abcdef0123456789abcdef.png';
  const URL_OK = 'https://cdn.example/viralt/campaigns/7/0123456789abcdef0123456789abcdef.png';

  const goTo = async (user: ReturnType<typeof userEvent.setup>, step: string) => {
    while (selectedStep() !== step) {
      await user.click(screen.getByRole('button', { name: 'campaignBuilder.nextStep' }));
    }
  };

  afterEach(() => {
    mocks.upload.mockReset();
  });

  it('Aparência: the cover is a file upload, the logo comes from the brand; no image URL field', async () => {
    const user = userEvent.setup();
    const { container } = renderBuilder();
    await goTo(user, 'appearance');

    expect(screen.getByLabelText('campaignBuilder.appearance.cover')).toHaveAttribute('type', 'file');
    // Feature 014 (brands.md §7): read-only logo of the brand, edited in the brand (new tab).
    expect(screen.queryByLabelText('campaignBuilder.appearance.logo')).not.toBeInTheDocument();
    expect(screen.getByText('campaignBuilder.appearance.brandLogoMissing')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /campaignBuilder\.appearance\.brandLogoAdd/ }))
      .toHaveAttribute('href', '/brands/1?from=builder');
    expect(container.querySelectorAll('input[type="url"]')).toHaveLength(0);
  });

  it('Prêmios: each prize image is a file upload; there is no image URL field', async () => {
    const user = userEvent.setup();
    const { container } = renderBuilder();
    await goTo(user, 'prizes');
    await user.click(screen.getByRole('button', { name: 'campaignBuilder.prizes.add' }));

    expect(screen.getByLabelText('campaignBuilder.prizes.image')).toHaveAttribute('type', 'file');
    expect(container.querySelectorAll('input[type="url"]')).toHaveLength(0);
  });

  it('blocks "Próximo: Revisar" and the review tab while an image uploads, with a hint (FR-014)', async () => {
    let finishUpload: (value: CampaignImageUpload) => void = () => undefined;
    mocks.upload.mockImplementation(() => new Promise<CampaignImageUpload>((resolve) => { finishUpload = resolve; }));
    const user = userEvent.setup();
    renderBuilder();
    await goTo(user, 'appearance');

    await user.upload(
      screen.getByLabelText('campaignBuilder.appearance.cover'),
      new File(['png'], 'cover.png', { type: 'image/png' }),
    );
    expect(mocks.upload).toHaveBeenCalledTimes(1);

    // Other steps stay reachable while the upload runs.
    await user.click(screen.getByRole('button', { name: 'campaignBuilder.nextStep' }));
    expect(selectedStep()).toBe('settings');

    const next = screen.getByRole('button', { name: 'campaignBuilder.nextStep' });
    expect(next).toBeDisabled();
    expect(next).toHaveAccessibleDescription('campaignBuilder.uploadsPending');
    expect(screen.getByText('campaignBuilder.uploadsPending')).toBeInTheDocument();
    const reviewTab = screen.getAllByRole('tab').find((tab) => stepOf(tab) === 'review')!;
    expect(reviewTab).toBeDisabled();

    // The upload ends (even with the Aparência step unmounted): the lock is released.
    await act(async () => finishUpload({ key: KEY, url: URL_OK }));
    await waitFor(() => expect(screen.getByRole('button', { name: 'campaignBuilder.nextStep' })).toBeEnabled());
    expect(screen.queryByText('campaignBuilder.uploadsPending')).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'campaignBuilder.nextStep' }));
    expect(selectedStep()).toBe('review');
    // The review shows a thumbnail of the uploaded cover instead of the link text (FR-011).
    expect(screen.getByRole('img', { name: 'imageUpload.thumbAlt' })).toHaveAttribute('src', URL_OK);
  });
});

describe('builder image values', () => {
  it('loads the key from the raw field and the URL from *Url; saves only the key', () => {
    const key = 'campaigns/7/0123456789abcdef0123456789abcdef.webp';
    expect(toImageValue(key, 'https://cdn.example/a.webp')).toEqual({ key, url: 'https://cdn.example/a.webp' });
    // Legacy link without *Url: still displayed, saved unchanged.
    expect(toImageValue('https://old.example/a.png', null)).toEqual({ key: 'https://old.example/a.png', url: 'https://old.example/a.png' });
    expect(toImageValue('', null)).toBeNull();
    expect(toImageValue(null, 'https://cdn.example/a.webp')).toBeNull();

    expect(imageKeyOf({ key, url: 'https://cdn.example/a.webp' })).toBe(key);
    expect(imageKeyOf(null)).toBe('');
  });
});

describe('getReviewPendings', () => {
  const visitPage = {
    key: 'a',
    entryType: ENTRY_ACTION_TYPE.VISIT_PAGE,
    title: 'Visite',
    entries: 1,
    daily: false,
    mandatory: false,
    unlockAfterPoints: 0,
    targetUrl: 'https://example.com',
  };
  const prize: PrizeFormItem = { key: 1, title: 'Café', description: '', image: null, quantity: 1, prizeType: 0, couponCode: '', sortOrder: 1 };

  it('blocks on no brand, empty title, no task, invalid task and (draw only) no prize', () => {
    expect(getReviewPendings({ basic: DEFAULT_BASIC, entryItems: [], prizeItems: [] }).map((p) => p.key))
      .toEqual(['brand', 'title', 'entriesMissing', 'prizesMissing']);
    expect(getReviewPendings({
      basic: { ...DEFAULT_BASIC, brandId: 1, title: 'Café' },
      entryItems: [{ ...visitPage, targetUrl: 'nope' }],
      prizeItems: [prize],
    }).map((p) => p.key)).toEqual(['entriesInvalid']);
    // Leaderboard (2) does not need a prize.
    expect(getReviewPendings({
      basic: { ...DEFAULT_BASIC, brandId: 1, title: 'Café', entryType: 2 }, entryItems: [visitPage], prizeItems: [],
    })).toEqual([]);
  });
});
