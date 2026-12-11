import { useState, useEffect, useCallback, useRef, type ReactNode } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faArrowLeft, faArrowRight, faRocket, faSpinner } from '@fortawesome/free-solid-svg-icons';
import { useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { useCampaign } from '../../hooks/useCampaign';
import { usePrize } from '../../hooks/usePrize';
import { useCampaignEntry } from '../../hooks/useCampaignEntry';
import { useContainerWidth } from '../../hooks/useContainerWidth';
import { toBgImageMode, toBgOverlay } from '../../types/campaign';
import type { CampaignInfo, CampaignInsertInfo, CampaignUpdateInfo } from '../../types/campaign';
import type { EntryMethod, EntryMethodFormItem } from '../../types/campaignEntry';
import type {
  BuilderAppearanceValues, BuilderBasicValues, BuilderLoginValues, BuilderSettingsValues, CampaignBuilderFormState,
  PrizeFormItem,
} from '../../types/campaignBuilder';
import { ApiError, getSessionUserId } from '../../Services/apiHelpers';
import { useAuth } from '../../hooks/useAuth';
import EmailConfirmationBanner from '../../Components/EmailConfirmationBanner';
import EmailRequiredNotice from './EmailRequiredNotice';
import { hasEntryMethodErrors, type EntryMethodErrorCode } from '../../Services/entryMethodValidation';
import { buildPreviewModel } from '../../Services/campaignPreviewModel';
import {
  brandTargetMode, entryTypeBrandNetwork, isBrandProfileForced, usesBrandProfile,
} from '../../Services/entryActionCatalog';
import { brandProfileUrl, toEntryBrandContext, type EntryBrandState } from '../../Services/brandTarget';
import { brandErrorMessage } from '../../Services/brandErrors';
import { brandNetworkName } from '../../Components/BrandNetworkTile';
import BrandPicker, { BRAND_PICKER_ID, type BrandMissingProfiles } from './steps/BrandPicker';
import { selectedCampaignBrand, useBuilderBrands } from './useBuilderBrands';
import type { PrizeInfo, PrizeInsertInfo } from '../../types/prize';
import type { ImageValue } from '../../types/image';
import EntriesStep from './steps/EntriesStep';
import BasicStep from './steps/BasicStep';
import PrizesStep, { AddPrizeButton, type PrizeField } from './steps/PrizesStep';
import LoginStep from './steps/LoginStep';
import AppearanceStep from './steps/AppearanceStep';
import SettingsStep from './steps/SettingsStep';
import ReviewStep from './steps/ReviewStep';
import {
  BUILDER_STEPS, DEFAULT_APPEARANCE, DEFAULT_BASIC, DEFAULT_LOGIN, DEFAULT_SETTINGS, OPTIONAL_STEPS,
  getReviewPendings, imageKeyOf, toEntryFormItem, toEntryPayload, toImageValue, useFieldSetter, type BuilderStepId,
} from './formState';
import { PageContainer, PageHeader } from '../../Components/ui/PageContainer';
import { Card, CardDescription, CardTitle } from '../../Components/ui/Card';
import { Button } from '../../Components/ui/Button';
import { Alert } from '../../Components/ui/Alert';
import { Badge } from '../../Components/ui/Badge';
import { Tabs, type TabItem, type TabStatus } from '../../Components/ui/Tabs';
import { useConfirm } from '../../Components/ui/ConfirmModal';
import { cn } from '../../Components/ui/cn';
import Breadcrumb from '../../Components/Breadcrumb';
import CampaignPreview from '../../Components/CampaignPreview';
import { isBrandDefaultBg } from '../../Components/campaignTheme';
import { CampaignStatusBadge, DEFAULT_ENTRY_TYPE, ENTRY_TYPE_DRAW } from '../../Components/CampaignStatusBadge';

/** Builder steps, in order: basic → entries → prizes → login → appearance → settings → review. */
const TABS: readonly BuilderStepId[] = BUILDER_STEPS;

/** Id of the "wait for the uploads" hint (aria-describedby of the blocked buttons, FR-014). */
const UPLOADS_PENDING_HINT_ID = 'builder-uploads-pending';

let prizeKeyCounter = 0;

/** Refusal of `POST api/Campaign/insert` (403) while the organizer's e-mail is not confirmed. */
export const EMAIL_NOT_CONFIRMED = 'EMAIL_NOT_CONFIRMED';

/**
 * Task field error of a brand refusal of the API (feature 014): `BRAND_PROFILE_MISSING` (network
 * null = the brand website) and `URL_NOT_FROM_BRAND`; null for any other error.
 */
export const brandEntryErrorCode = (err: unknown): EntryMethodErrorCode | null => {
  if (!(err instanceof ApiError)) return null;
  if (err.code === 'BRAND_PROFILE_MISSING') return err.network === null ? 'brandSiteMissing' : 'brandProfileMissing';
  if (err.code === 'URL_NOT_FROM_BRAND') return 'urlNotFromBrand';
  return null;
};

const CampaignBuilder = () => {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { loadProfile } = useAuth();
  const confirm = useConfirm();
  // Band decided by the width of the builder container, never the viewport
  // (docs/design/builder-layout.md §2.5): `wide` → vertical steps + preview at 100 %; `medium` →
  // horizontal stepper + preview at 75 %; `narrow` → horizontal stepper + "Ver preview" button.
  const { ref: builderRef, band } = useContainerWidth();
  const isNarrow = band === 'narrow';
  const { campaignId } = useParams<{ campaignId: string }>();
  const isEditing = !!campaignId;

  const { getCampaignById, getCampaignFull, insertCampaign, updateCampaign } = useCampaign();
  const { listByCampaign: listPrizes, getPrizeById, insertPrize, updatePrize, deletePrize } = usePrize();
  const {
    listEntryMethods, insertEntryMethod, updateEntryMethod, reorderEntryMethods, deleteEntryMethod,
  } = useCampaignEntry();

  const [activeTab, setActiveTab] = useState<string>('basic');
  /** The review was reached once: missing required data is shown as an error from then on. */
  const [reviewReached, setReviewReached] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);
  // Edit mode: campaign as loaded, so fields without a form control are sent back unchanged
  const [loadedCampaign, setLoadedCampaign] = useState<CampaignInfo | null>(null);
  /**
   * Edit mode: campaign, tasks and prizes fully loaded. Until then saving is blocked — the update
   * overwrites the whole row, so saving a half-loaded form would erase the saved values.
   */
  const [editLoaded, setEditLoaded] = useState(false);
  const loadPending = isEditing && !editLoaded;

  // Form state, one object per step (the steps receive it by props).
  const [basic, setBasic] = useState<BuilderBasicValues>(DEFAULT_BASIC);
  const [login, setLogin] = useState<BuilderLoginValues>(DEFAULT_LOGIN);
  const [appearance, setAppearance] = useState<BuilderAppearanceValues>(DEFAULT_APPEARANCE);
  const [settings, setSettings] = useState<BuilderSettingsValues>(DEFAULT_SETTINGS);
  const setBasicField = useFieldSetter(setBasic);
  const setLoginField = useFieldSetter(setLogin);
  const setAppearanceField = useFieldSetter(setAppearance);
  const setSettingsField = useFieldSetter(setSettings);

  // Step: entry actions ("Métodos de pontuar")
  const [entryItems, setEntryItems] = useState<EntryMethodFormItem[]>([]);
  /** Shows every entry error once the organizer left the step or reached the review. */
  const [entriesValidated, setEntriesValidated] = useState(false);

  // Step: prizes
  const [prizeItems, setPrizeItems] = useState<PrizeFormItem[]>([]);

  /**
   * Image uploads in progress (ImageUpload `onUploadingChange`, FR-014): while > 0, publishing and
   * moving to the review are blocked, so a half-uploaded image is never saved.
   */
  const [uploadingCount, setUploadingCount] = useState(0);
  const uploadsPending = uploadingCount > 0;
  const handleUploadingChange = useCallback((uploading: boolean) => {
    setUploadingCount((count) => Math.max(0, count + (uploading ? 1 : -1)));
  }, []);

  /**
   * What already exists on the server: entry/prize ids (to delete the ones removed from the form)
   * and the campaign created by a publish attempt that failed half-way (a retry updates it instead
   * of inserting a duplicate).
   */
  const persistedEntryIdsRef = useRef<Set<number>>(new Set());
  const persistedPrizeIdsRef = useRef<Set<number>>(new Set());
  const createdCampaignRef = useRef<CampaignInfo | null>(null);

  // --- Brand (feature 014, docs/design/brands.md §6) ---
  const [searchParams] = useSearchParams();
  const preferredBrandId = Number(searchParams.get('brandId')) || null;
  const brandsState = useBuilderBrands({ enabled: true });
  /** The API refused a brand change (409 `BRAND_CHANGE_NOT_ALLOWED`): the brand is fixed from now on. */
  const [brandLockedByServer, setBrandLockedByServer] = useState(false);
  /** The organizer left the "Básico" step once: a missing brand shows its error from then on. */
  const [basicLeft, setBasicLeft] = useState(false);
  /** Refusals of the last save per task key (`BRAND_PROFILE_MISSING`, `URL_NOT_FROM_BRAND`). */
  const [entryServerErrors, setEntryServerErrors] = useState<Record<string, EntryMethodErrorCode>>({});
  const preferredAppliedRef = useRef(false);

  // Load existing campaign data for editing. The campaign and the prizes are read through REST
  // (`api/Campaign/get`, `api/Prize/get`): GraphQL hides `password`, `geoCountries`, the welcome
  // e-mail and `couponCode`, and the update overwrites the whole row — loading them empty would
  // erase them on the next save.
  useEffect(() => {
    if (!isEditing) return undefined;
    const id = parseInt(campaignId!, 10);
    let cancelled = false;

    // The tasks come from the organizer REST list, which carries the secret code (GraphQL never
    // does); if it fails, the GraphQL tasks are used (a secret code then has to be typed again).
    const loadEntries = async (): Promise<EntryMethod[]> => {
      try {
        const listed = await listEntryMethods(id);
        if (listed.sucesso) return listed.entryMethods;
      } catch {
        // falls back to GraphQL below
      }
      const detail = await getCampaignById(id);
      return detail.entryMethods ?? [];
    };

    // The prize list comes from GraphQL (no `couponCode`); each prize is then read in full.
    const loadPrizes = async (): Promise<PrizeInfo[]> => {
      const listed = await listPrizes(id);
      if (!listed.sucesso) throw new Error(listed.mensagem || 'Failed to load prizes');
      return Promise.all(listed.prizes.map(async (prize) => {
        const full = await getPrizeById(prize.prizeId);
        if (!full.sucesso || !full.prize) throw new Error(full.mensagem || 'Failed to load prize');
        return full.prize;
      }));
    };

    const load = async () => {
      const result = await getCampaignFull(id);
      if (!result.sucesso || !result.campaign) throw new Error(result.mensagem || 'Failed to load campaign');
      const [entries, prizes] = await Promise.all([loadEntries(), loadPrizes()]);
      if (cancelled) return;

      const c = result.campaign;
      setLoadedCampaign(c);
      setBasic({
        brandId: c.brandId ?? c.brand?.brandId ?? null,
        title: c.title || '',
        description: c.description || '',
        startTime: c.startTime || '',
        endTime: c.endTime || '',
        timezone: c.timezone || '',
        // An unknown loaded value (e.g. 0) is kept as is: no option is checked and the review
        // shows "unknown" until the organizer picks a type.
        entryType: c.entryType ?? DEFAULT_ENTRY_TYPE,
        winnerCount: c.winnerCount ?? 1,
        password: c.password || '',
      });
      setLogin({
        nameRequired: c.nameRequired,
        emailRequired: c.emailRequired || c.requireEmailVerification,
        phoneRequired: c.phoneRequired,
        requireEmailVerification: c.requireEmailVerification,
      });
      setAppearance({
        themePrimaryColor: c.themePrimaryColor || DEFAULT_APPEARANCE.themePrimaryColor,
        themeSecondaryColor: c.themeSecondaryColor || DEFAULT_APPEARANCE.themeSecondaryColor,
        // The legacy white default (and null) is the brand default now ('').
        themeBgColor: isBrandDefaultBg(c.themeBgColor) ? '' : (c.themeBgColor ?? ''),
        themeFont: c.themeFont || '',
        // Key from the raw field, display URL from `logoImageUrl` (feature 007).
        logoImage: toImageValue(c.logoImage, c.logoImageUrl),
        topImage: toImageValue(c.topImage, c.topImageUrl),
        bgImage: toImageValue(c.bgImage, c.bgImageUrl),
        bgImageMode: toBgImageMode(c.bgImageMode),
        bgOverlay: toBgOverlay(c.bgOverlay),
        customCss: c.customCss || '',
      });
      setSettings({
        termsUrl: c.termsUrl || '',
        redirectUrl: c.redirectUrl || '',
        geoCountries: c.geoCountries || '',
        blockVpn: c.blockVpn,
        welcomeEmailEnabled: c.welcomeEmailEnabled,
        welcomeEmailSubject: c.welcomeEmailSubject || '',
        welcomeEmailBody: c.welcomeEmailBody || '',
        gaTrackingId: c.gaTrackingId || '',
        fbPixelId: c.fbPixelId || '',
        tiktokPixelId: c.tiktokPixelId || '',
        gtmId: c.gtmId || '',
      });
      persistedEntryIdsRef.current = new Set(entries.map((entry) => entry.entryId));
      setEntryItems(entries.map((entry) => {
        const item = toEntryFormItem(entry, c.timezone);
        // Feature 014: Instagram follow/visit profile always use the brand profile (forced by the API).
        return isBrandProfileForced(item.entryType) ? { ...item, useBrandProfile: true } : item;
      }));

      persistedPrizeIdsRef.current = new Set(prizes.map((p) => p.prizeId));
      setPrizeItems(prizes.map((p) => ({
        key: ++prizeKeyCounter,
        prizeId: p.prizeId,
        minEntriesRequired: p.minEntriesRequired,
        title: p.title,
        description: p.description || '',
        image: toImageValue(p.image, p.imageUrl),
        quantity: p.quantity,
        prizeType: p.prizeType,
        couponCode: p.couponCode || '',
        sortOrder: p.sortOrder,
      })));
      setEditLoaded(true);
    };

    load().catch(() => {
      if (!cancelled) setError(t('campaignBuilder.loadFailed'));
    });
    return () => { cancelled = true; };
  }, [campaignId, isEditing, getCampaignById, getCampaignFull, listEntryMethods, listPrizes, getPrizeById, t]);

  const addPrize = useCallback(() => {
    setPrizeItems((prev) => [...prev, {
      key: ++prizeKeyCounter,
      title: '',
      description: '',
      image: null,
      quantity: 1,
      prizeType: 0,
      couponCode: '',
      sortOrder: prev.length + 1,
    }]);
  }, []);

  const removePrize = useCallback((key: number) => {
    setPrizeItems((prev) => prev.filter((p) => p.key !== key));
  }, []);

  const updatePrizeField = useCallback((key: number, field: PrizeField, value: string | number) => {
    setPrizeItems((prev) => prev.map((p) =>
      p.key === key ? { ...p, [field]: value } : p
    ));
  }, []);

  /** Prize image uploaded/removed (a removed prize is ignored: its key is no longer in the list). */
  const updatePrizeImage = useCallback((key: number, image: ImageValue | null) => {
    setPrizeItems((prev) => prev.map((p) => (p.key === key ? { ...p, image } : p)));
  }, []);

  /**
   * Changes step. Never blocked by optional steps or errors (entry-methods.md §5); leaving
   * "entries" (or reaching the review) only reveals its errors. The review waits for the image
   * uploads in progress (FR-014).
   */
  const changeTab = (next: string) => {
    if (next === 'review' && uploadsPending) return;
    if (activeTab === 'basic' && next !== 'basic') setBasicLeft(true);
    if (activeTab === 'entries' || next === 'review') setEntriesValidated(true);
    if (next === 'review') setReviewReached(true);
    setActiveTab(next);
  };

  const goNext = () => {
    const idx = TABS.indexOf(activeTab as BuilderStepId);
    if (idx < TABS.length - 1) changeTab(TABS[idx + 1]);
  };

  const goPrev = () => {
    const idx = TABS.indexOf(activeTab as BuilderStepId);
    if (idx > 0) changeTab(TABS[idx - 1]);
  };

  // --- Brand state (feature 014) ---
  const savedCampaign = createdCampaignRef.current ?? loadedCampaign;
  const canChangeBrand = !brandLockedByServer && savedCampaign?.canChangeBrand !== false;
  const listedBrand = brandsState.findBrand(basic.brandId);
  const campaignBrand = selectedCampaignBrand(basic.brandId, listedBrand, savedCampaign?.brand);
  const brandNetworks = brandsState.networks;

  // New campaign (or a legacy one without brand): `?brandId=` of the owner, else the only brand.
  const { status: brandsStatus, brands: brandList, findBrand } = brandsState;
  useEffect(() => {
    if (brandsStatus !== 'ready' || basic.brandId || !canChangeBrand) return;
    if (isEditing && !editLoaded) return;
    if (!preferredAppliedRef.current) {
      preferredAppliedRef.current = true;
      const preferred = findBrand(preferredBrandId);
      if (preferred) {
        setBasicField('brandId', preferred.brandId);
        return;
      }
    }
    if (brandList.length === 1) setBasicField('brandId', brandList[0].brandId);
  }, [brandsStatus, brandList, findBrand, basic.brandId, canChangeBrand, isEditing, editLoaded, preferredBrandId, setBasicField]);

  const selectBrand = useCallback((brandId: number) => {
    setBasicField('brandId', brandId);
    // The refusals were about the previous brand.
    setEntryServerErrors({});
  }, [setBasicField]);

  const goToBasic = useCallback(() => {
    setActiveTab('basic');
    window.requestAnimationFrame(() => document.getElementById(BRAND_PICKER_ID)?.focus());
  }, []);

  const entryBrandState: EntryBrandState = {
    brand: campaignBrand,
    // The brand rules wait for the brand data (list loaded and the chosen brand in it).
    ready: brandsState.status === 'ready' && (!basic.brandId || !!listedBrand),
    networks: brandNetworks,
    onRefresh: brandsState.reload,
    refreshing: brandsState.refreshing,
    onGoToBasic: goToBasic,
  };
  const brandContext = toEntryBrandContext(entryBrandState);

  /** Tasks of the brand profile whose network the chosen brand lacks (brands.md §6.4). */
  const missingBrandProfiles = ((): BrandMissingProfiles | null => {
    if (!listedBrand) return null;
    const networks = new Set<number>();
    let count = 0;
    for (const item of entryItems) {
      if (!usesBrandProfile(item, brandNetworks)) continue;
      const mode = brandTargetMode(item.entryType, brandNetworks);
      if (mode !== 'network' && mode !== 'forcedProfile') continue;
      const network = entryTypeBrandNetwork(item.entryType, brandNetworks);
      if (network === null || brandProfileUrl(listedBrand, network)) continue;
      networks.add(network);
      count += 1;
    }
    if (count === 0) return null;
    const names = [...networks].map((network) =>
      brandNetworkName(t, network, brandNetworks.find((info) => info.network === network)?.name));
    return { networks: names.join(', '), count };
  })();

  /** Task edited: its server refusal no longer applies. */
  const handleEntriesChange = (next: EntryMethodFormItem[]) => {
    const before = new Map(entryItems.map((item) => [item.key, item]));
    setEntryItems(next);
    setEntryServerErrors((errors) => {
      if (Object.keys(errors).length === 0) return errors;
      const kept: Record<string, EntryMethodErrorCode> = {};
      for (const item of next) {
        if (errors[item.key] && before.get(item.key) === item) kept[item.key] = errors[item.key];
      }
      return kept;
    });
  };

  const formState: CampaignBuilderFormState = { basic, login, appearance, settings, entryItems, prizeItems };
  const pendings = getReviewPendings(formState, brandContext);
  const canPublish = pendings.length === 0 && !loadPending;
  const entriesInvalid = hasEntryMethodErrors(entryItems, { campaignEndTime: basic.endTime, brand: brandContext })
    || Object.keys(entryServerErrors).length > 0;
  const missingEntries = entryItems.length === 0;
  const missingPrizes = basic.entryType === ENTRY_TYPE_DRAW && prizeItems.length === 0;
  const missingBrand = !basic.brandId;

  // Preview: rebuilt from the form on every render (no request, nothing saved; research R11).
  const previewModel = buildPreviewModel(formState, savedCampaign, { brand: campaignBrand, networks: brandNetworks });

  /**
   * Saves the entry actions in list order: update the saved ones, insert the new ones, delete the
   * ones removed from the form, then persist the order (contracts/entry-methods-api.md §1).
   */
  const saveEntries = async (targetCampaignId: number) => {
    const savedIds: number[] = [];
    const savedKeys = new Map<string, number>();
    for (const [index, item] of entryItems.entries()) {
      const payload = toEntryPayload(item, targetCampaignId, index, basic.timezone);
      let result: Awaited<ReturnType<typeof insertEntryMethod>>;
      try {
        result = item.entryId
          ? await updateEntryMethod({ ...payload, entryId: item.entryId })
          : await insertEntryMethod(payload);
      } catch (err) {
        // Feature 014: a brand refusal goes to the task link (brands.md §9.2).
        const code = brandEntryErrorCode(err);
        if (code) {
          setEntryServerErrors((prev) => ({ ...prev, [item.key]: code }));
          setEntriesValidated(true);
        }
        throw err;
      }
      if (!result.sucesso || !result.entryMethod) {
        throw new Error(result.mensagem || t('campaignBuilder.entries.saveFailed'));
      }
      const id = result.entryMethod.entryId;
      savedIds.push(id);
      savedKeys.set(item.key, id);
      persistedEntryIdsRef.current.add(id);
    }
    // New items now have an id: a retry updates them instead of inserting duplicates.
    setEntryItems((prev) => prev.map((item) => (savedKeys.has(item.key) ? { ...item, entryId: savedKeys.get(item.key) } : item)));

    const kept = new Set(savedIds);
    for (const id of [...persistedEntryIdsRef.current]) {
      if (kept.has(id)) continue;
      const result = await deleteEntryMethod(id);
      if (!result.sucesso) throw new Error(result.mensagem || t('campaignBuilder.entries.saveFailed'));
      persistedEntryIdsRef.current.delete(id);
    }

    if (savedIds.length > 0) {
      const result = await reorderEntryMethods(savedIds.map((entryId, sortOrder) => ({ entryId, sortOrder })));
      if (!result.sucesso) throw new Error(result.mensagem || t('campaignBuilder.entries.saveFailed'));
    }
  };

  const handlePublish = async () => {
    if (uploadsPending || loadPending) return;
    setSubmitting(true);
    setError(null);
    setSuccess(null);

    try {
      const campaignData: CampaignInsertInfo = {
        userId: 0,
        title: basic.title,
        description: basic.description,
        startTime: basic.startTime || null,
        endTime: basic.endTime || null,
        // 2 = Active in the backend status column (1 is Scheduled); see CampaignStatusBadge.
        status: 2,
        // Step "Login" (optional): default name and e-mail required, no verification.
        nameRequired: login.nameRequired,
        // "Exigir confirmação de e-mail" turns "E-mail obrigatório" on (entry-methods.md §11.3).
        emailRequired: login.emailRequired || login.requireEmailVerification,
        phoneRequired: login.phoneRequired,
        minAge: null,
        // Images: only the key (or the unchanged legacy link); '' removes it (feature 007).
        bgImage: imageKeyOf(appearance.bgImage),
        topImage: imageKeyOf(appearance.topImage),
        youtubeUrl: '',
        customCss: appearance.customCss,
        minEntry: null,
        slug: null,
        timezone: basic.timezone || null,
        maxEntriesPerUser: null,
        winnerCount: basic.winnerCount,
        // Created as a draft: the API refuses to publish without entry actions (research R9).
        isPublished: false,
        password: basic.password || null,
        themePrimaryColor: appearance.themePrimaryColor || null,
        themeSecondaryColor: appearance.themeSecondaryColor || null,
        themeBgColor: appearance.themeBgColor || null,
        themeFont: appearance.themeFont || null,
        logoImage: imageKeyOf(appearance.logoImage),
        termsUrl: settings.termsUrl || null,
        redirectUrl: settings.redirectUrl || null,
        welcomeEmailEnabled: settings.welcomeEmailEnabled,
        welcomeEmailSubject: settings.welcomeEmailSubject || null,
        welcomeEmailBody: settings.welcomeEmailBody || null,
        geoCountries: settings.geoCountries || null,
        blockVpn: settings.blockVpn,
        requireEmailVerification: login.requireEmailVerification,
        entryType: basic.entryType,
        gaTrackingId: settings.gaTrackingId || null,
        fbPixelId: settings.fbPixelId || null,
        tiktokPixelId: settings.tiktokPixelId || null,
        gtmId: settings.gtmId || null,
        // Feature 014: required (400 `BRAND_REQUIRED`); the logo comes from the brand.
        brandId: basic.brandId ?? null,
        language: null,
        // Always sent (the update overwrites the whole row): loaded value or default 1/2.
        bgImageMode: appearance.bgImageMode,
        bgOverlay: appearance.bgOverlay,
      };

      // The backend overwrites the whole row: fields without a form control (status, slug, video,
      // counters…) come from the saved campaign (read in full through REST, so the fields GraphQL
      // hides — password, countries, welcome e-mail — reach the form and go back unchanged);
      // userId falls back to the session. Images and background options come from the form.
      const buildUpdate = (id: number, base: CampaignInfo | null, isPublished: boolean): CampaignUpdateInfo => ({
        ...campaignData,
        campaignId: id,
        userId: base?.userId || getSessionUserId() || 0,
        ...(base ? {
          status: base.status,
          minAge: base.minAge,
          youtubeUrl: base.youtubeUrl,
          minEntry: base.minEntry,
          slug: base.slug,
          maxEntriesPerUser: base.maxEntriesPerUser,
          language: base.language,
          totalEntries: base.totalEntries,
          totalParticipants: base.totalParticipants,
          viewCount: base.viewCount,
        } : {}),
        isPublished,
      });

      // 1. Campaign: update (edit or retry after a half-way failure) or insert as a draft.
      //    An already published campaign stays published.
      let resultCampaignId: number;
      let base: CampaignInfo | null = createdCampaignRef.current ?? loadedCampaign;
      if (isEditing || createdCampaignRef.current) {
        resultCampaignId = isEditing ? parseInt(campaignId!, 10) : createdCampaignRef.current!.campaignId;
        const result = await updateCampaign(buildUpdate(resultCampaignId, base, base?.isPublished ?? false));
        if (!result.sucesso) throw new Error(result.mensagem || t('campaignBuilder.updateFailed'));
        if (result.campaign) base = result.campaign;
      } else {
        const result = await insertCampaign(campaignData);
        if (!result.sucesso || !result.campaign) throw new Error(result.mensagem || t('campaignBuilder.createFailed'));
        resultCampaignId = result.campaign.campaignId;
        base = result.campaign;
        createdCampaignRef.current = result.campaign;
      }

      // 2. Entry actions.
      await saveEntries(resultCampaignId);

      // 3. Prizes: saved ones are updated (not inserted again), new ones inserted, and saved ones
      //    removed from the form are deleted.
      const savedPrizeKeys = new Map<number, number>();
      for (const prize of prizeItems) {
        const prizeData: PrizeInsertInfo = {
          campaignId: resultCampaignId,
          title: prize.title,
          description: prize.description || null,
          image: imageKeyOf(prize.image),
          quantity: prize.quantity,
          prizeType: prize.prizeType,
          couponCode: prize.couponCode || null,
          sortOrder: prize.sortOrder,
          minEntriesRequired: prize.minEntriesRequired ?? null,
        };
        const saved = prize.prizeId
          ? await updatePrize({ ...prizeData, prizeId: prize.prizeId })
          : await insertPrize(prizeData);
        if (!saved.sucesso) throw new Error(saved.mensagem || t('campaignBuilder.genericError'));
        const savedId = saved.prize?.prizeId ?? prize.prizeId;
        if (savedId) {
          savedPrizeKeys.set(prize.key, savedId);
          persistedPrizeIdsRef.current.add(savedId);
        }
      }
      setPrizeItems((prev) => prev.map((p) => (savedPrizeKeys.has(p.key) ? { ...p, prizeId: savedPrizeKeys.get(p.key) } : p)));
      const keptPrizeIds = new Set(savedPrizeKeys.values());
      for (const id of [...persistedPrizeIdsRef.current]) {
        if (keptPrizeIds.has(id)) continue;
        const removed = await deletePrize(id);
        if (!removed.sucesso) throw new Error(removed.mensagem || t('campaignBuilder.genericError'));
        persistedPrizeIdsRef.current.delete(id);
      }

      // 4. Publish (only now there are entry actions on the server).
      if (!base?.isPublished) {
        const result = await updateCampaign(buildUpdate(resultCampaignId, base, true));
        if (!result.sucesso) throw new Error(result.mensagem || t('campaignBuilder.publishFailed'));
        if (createdCampaignRef.current) {
          createdCampaignRef.current = result.campaign ?? { ...createdCampaignRef.current, isPublished: true };
        }
      }

      setSuccess(isEditing ? t('campaignBuilder.updated') : t('campaignBuilder.published'));
      setTimeout(() => navigate('/campaigns'), 1500);
    } catch (err) {
      // The session said "confirmed" but the API refuses: show the refusal and reload GET /me, so
      // the "Confirme seu e-mail" notice (with "Reenviar") shows above the form, which is kept.
      if (err instanceof ApiError && err.code === EMAIL_NOT_CONFIRMED) {
        toast.error(err.message || t('campaignBuilder.emailRequired.title'));
        void loadProfile();
        return;
      }
      // Feature 014 (brands.md §6.3 and §11): brand refusals of the campaign.
      if (err instanceof ApiError && err.code === 'BRAND_CHANGE_NOT_ALLOWED') {
        const savedBrandId = savedCampaign?.brandId ?? savedCampaign?.brand?.brandId ?? null;
        setBasicField('brandId', savedBrandId);
        setBrandLockedByServer(true);
        toast.error(brandErrorMessage(t, err));
        goToBasic();
        return;
      }
      if (err instanceof ApiError && (err.code === 'BRAND_REQUIRED' || err.code === 'BRAND_NOT_FOUND')) {
        if (err.code === 'BRAND_NOT_FOUND') {
          setBasicField('brandId', null);
          brandsState.reload();
        }
        setBasicLeft(true);
        toast.error(brandErrorMessage(t, err));
        goToBasic();
        return;
      }
      const brandCode = brandEntryErrorCode(err);
      if (brandCode && err instanceof ApiError) {
        // A brand change revalidates the tasks: the refusal goes to the tasks of that network.
        const affected = entryItems.filter((item) => {
          if (!usesBrandProfile(item, brandNetworks) && brandCode !== 'urlNotFromBrand') return false;
          const mode = brandTargetMode(item.entryType, brandNetworks);
          if (brandCode === 'brandSiteMissing') return mode === 'site';
          if (brandCode === 'brandProfileMissing') return entryTypeBrandNetwork(item.entryType, brandNetworks) === err.network;
          return false;
        });
        if (affected.length > 0) {
          setEntryServerErrors((prev) => {
            const next = { ...prev };
            for (const item of affected) next[item.key] = brandCode;
            return next;
          });
        }
        setEntriesValidated(true);
        toast.error(t('campaignBuilder.errorTitle'), {
          description: brandErrorMessage(t, err, {
            network: err.network !== null ? brandNetworkName(t, err.network, brandNetworks.find((info) => info.network === err.network)?.name) : '',
          }),
        });
        setActiveTab('entries');
        return;
      }
      toast.error(t('campaignBuilder.errorTitle'), {
        description: err instanceof Error && err.message ? err.message : t('campaignBuilder.genericError'),
      });
    } finally {
      setSubmitting(false);
    }
  };

  const requestPublish = async () => {
    if (uploadsPending || loadPending) return;
    const confirmed = await confirm({
      title: isEditing
        ? t('campaignBuilder.confirmUpdateTitle', { title: basic.title })
        : t('campaignBuilder.confirmPublishTitle', { title: basic.title }),
      description: isEditing
        ? t('campaignBuilder.confirmUpdateDescription')
        : t('campaignBuilder.confirmPublishDescription'),
      confirmLabel: isEditing ? t('campaignBuilder.update') : t('campaignBuilder.publish'),
      cancelLabel: t('shared.cancel'),
    });
    if (confirmed) await handlePublish();
  };

  const stepLabel = (id: string) => t(`campaignBuilder.steps.${id}`);

  const renderFooter = (id: BuilderStepId) => {
    const idx = TABS.indexOf(id);
    const isFirst = idx === 0;
    const isLast = idx === TABS.length - 1;
    const nextId = isLast ? null : TABS[idx + 1];
    // FR-014: "Publicar" and "Próximo: Revisar" wait for the image uploads.
    const blockedByUploads = uploadsPending && (isLast || nextId === 'review');
    return (
      <div
        className={cn(
          'flex flex-wrap items-center gap-2 border-t border-border px-5 py-4 @lg/form:px-6',
          // `narrow`: the footer is a bar stuck to the bottom of the screen, with "Ver preview"
          // on its own first line (builder-layout.md §4).
          isNarrow && 'sticky bottom-0 z-20 rounded-b-lg bg-surface/95 pb-[max(1rem,env(safe-area-inset-bottom))] backdrop-blur-sm',
        )}
      >
        {isNarrow && <CampaignPreview model={previewModel} variant="button" className="w-full @md/form:w-auto" />}
        {uploadsPending && (
          <p id={UPLOADS_PENDING_HINT_ID} className="flex w-full items-center gap-2 text-sm text-muted-foreground">
            <FontAwesomeIcon icon={faSpinner} className="motion-safe:animate-spin" aria-hidden="true" />
            {t('campaignBuilder.uploadsPending')}
          </p>
        )}
        <div className="flex min-w-0 flex-1 flex-wrap items-center justify-between gap-2">
          <Button
            variant="outline"
            onClick={goPrev}
            disabled={isFirst}
            leftIcon={<FontAwesomeIcon icon={faArrowLeft} aria-hidden="true" />}
          >
            {t('shared.previous')}
          </Button>
          {isLast ? (
            <Button
              variant="primary"
              onClick={requestPublish}
              disabled={!canPublish || uploadsPending}
              aria-describedby={blockedByUploads ? UPLOADS_PENDING_HINT_ID : undefined}
              loading={submitting}
              loadingText={t('campaignBuilder.publishing')}
              leftIcon={<FontAwesomeIcon icon={faRocket} aria-hidden="true" />}
            >
              {isEditing ? t('campaignBuilder.update') : t('campaignBuilder.publish')}
            </Button>
          ) : nextId && (
            <Button
              variant="secondary"
              onClick={goNext}
              disabled={blockedByUploads}
              aria-describedby={blockedByUploads ? UPLOADS_PENDING_HINT_ID : undefined}
              // The full name stays accessible; the next step's name is only shown from @md/form.
              aria-label={t('campaignBuilder.nextStep', { step: stepLabel(nextId) })}
              // `relative`: anchors the sr-only part of the label (it is absolutely positioned).
              className="relative min-w-0"
              rightIcon={<FontAwesomeIcon icon={faArrowRight} aria-hidden="true" />}
            >
              <span>
                {t('campaignBuilder.next')}
                <span className="@max-md/form:sr-only">: {stepLabel(nextId)}</span>
              </span>
            </Button>
          )}
        </div>
      </div>
    );
  };

  // The step card is the `@container/form`: every grid inside the steps follows its width
  // (builder-layout.md §4), never the viewport.
  const renderStep = (id: BuilderStepId, descriptionText: ReactNode, body: ReactNode, headerAction?: ReactNode) => (
    <Card as="section" aria-labelledby={`step-${id}-title`} className="@container/form min-w-0">
      <div className="flex flex-wrap items-start justify-between gap-4 px-5 pt-5 @lg/form:px-6 @lg/form:pt-6">
        <div className="min-w-0">
          <CardTitle id={`step-${id}-title`} className="text-xl">{stepLabel(id)}</CardTitle>
          <CardDescription>{descriptionText}</CardDescription>
        </div>
        {headerAction}
      </div>
      <div className="flex flex-col gap-5 p-5 @lg/form:p-6">{body}</div>
      {renderFooter(id)}
    </Card>
  );

  const stepContent: Record<BuilderStepId, ReactNode> = {
    basic: renderStep('basic', t('campaignBuilder.basic.description'), (
      <BasicStep
        values={basic}
        onChange={setBasicField}
        showTitleError={reviewReached}
        brandPicker={(
          <BrandPicker
            brands={brandsState.brands}
            count={brandsState.count}
            max={brandsState.max}
            status={brandsState.status}
            value={basic.brandId ?? null}
            onChange={selectBrand}
            locked={!canChangeBrand && !!basic.brandId}
            selected={campaignBrand}
            showError={basicLeft || reviewReached}
            refreshing={brandsState.refreshing}
            refreshedAt={brandsState.refreshedAt}
            onRefresh={brandsState.reload}
            missing={missingBrandProfiles}
          />
        )}
      />
    )),
    entries: renderStep('entries', t('campaignBuilder.entries.description'), (
      <EntriesStep
        items={entryItems}
        onChange={handleEntriesChange}
        brand={entryBrandState}
        serverErrors={entryServerErrors}
        showAllErrors={entriesValidated}
        campaign={{
          title: basic.title,
          endTime: basic.endTime,
          timezone: basic.timezone,
          campaignId: createdCampaignRef.current?.campaignId ?? loadedCampaign?.campaignId ?? null,
          emailRequired: login.emailRequired || login.requireEmailVerification,
        }}
      />
    )),
    prizes: renderStep(
      'prizes',
      t('campaignBuilder.prizes.description'),
      <PrizesStep
        items={prizeItems}
        onAdd={addPrize}
        onRemove={removePrize}
        onUpdate={updatePrizeField}
        onImageChange={updatePrizeImage}
        onUploadingChange={handleUploadingChange}
      />,
      prizeItems.length > 0 ? <AddPrizeButton onAdd={addPrize} /> : undefined,
    ),
    login: renderStep('login', t('campaignBuilder.login.description'), (
      <LoginStep values={login} onChange={setLoginField} />
    )),
    appearance: renderStep('appearance', t('campaignBuilder.appearance.description'), (
      <AppearanceStep
        values={appearance}
        onChange={setAppearanceField}
        onUploadingChange={handleUploadingChange}
        brand={campaignBrand}
        onGoToBasic={goToBasic}
      />
    )),
    settings: renderStep('settings', t('campaignBuilder.settings.description'), (
      <SettingsStep values={settings} onChange={setSettingsField} />
    )),
    review: renderStep('review', t('campaignBuilder.review.description'), (
      <ReviewStep form={formState} pendings={pendings} onEdit={changeTab} brand={campaignBrand} />
    )),
  };

  const stepStatus = (id: BuilderStepId): TabStatus | undefined => {
    switch (id) {
      case 'basic':
        if (basic.title && !missingBrand) return 'complete';
        return reviewReached || (missingBrand && basicLeft) ? 'error' : undefined;
      case 'entries':
        if (entriesInvalid) return entriesValidated ? 'error' : undefined;
        if (missingEntries) return reviewReached ? 'error' : undefined;
        return 'complete';
      case 'prizes':
        if (prizeItems.length > 0) return 'complete';
        return missingPrizes && reviewReached ? 'error' : undefined;
      default:
        // Optional steps and the review never show an error.
        return undefined;
    }
  };

  const stepTabLabel = (id: BuilderStepId): ReactNode => {
    if (!OPTIONAL_STEPS.has(id)) return stepLabel(id);
    // The badge is visible text inside the tab, so it is part of the accessible name ("Login, Opcional").
    // Tabs lays it out: same line in the horizontal stepper, below the label in the vertical one.
    return (
      <>
        <span>{stepLabel(id)}</span>
        <span className="rounded-full bg-muted px-1.5 py-px text-xs font-semibold text-muted-foreground">
          {t('campaignBuilder.optional')}
        </span>
      </>
    );
  };

  const countBadge = (count: number): ReactNode => (count > 0 ? (
    <Badge variant="neutral" className="ml-auto tabular-nums" aria-hidden="true">{count}</Badge>
  ) : undefined);

  const tabItems: TabItem[] = TABS.map((id) => ({
    id,
    label: stepTabLabel(id),
    status: stepStatus(id),
    // FR-014: the review is reached only after the image uploads end.
    disabled: id === 'review' && uploadsPending && activeTab !== 'review',
    badge: id === 'entries' ? countBadge(entryItems.length) : id === 'prizes' ? countBadge(prizeItems.length) : undefined,
    content: stepContent[id],
  }));

  const pageTitle = isEditing ? t('campaignBuilder.editTitle') : t('campaignBuilder.newTitle');

  return (
    <PageContainer variant="builder">
      <PageHeader
        breadcrumb={
          <Breadcrumb
            className="mb-1"
            label={t('shared.breadcrumb')}
            items={[
              { label: t('layout.nav.campaigns'), to: '/campaigns' },
              { label: pageTitle },
            ]}
          />
        }
        title={pageTitle}
        description={
          <span className="flex flex-wrap items-center gap-2">
            {!isEditing && <CampaignStatusBadge status={0} />}
            <span>{t('campaignBuilder.pageDescription')}</span>
          </span>
        }
      />

      {/* New campaign: the panel shell hides its notice here, so a 403 EMAIL_NOT_CONFIRMED shows it. */}
      {!isEditing && <EmailConfirmationBanner className="mb-6" />}

      {error && (
        <Alert
          variant="danger"
          className="mb-6"
          title={t('campaignBuilder.errorTitle')}
          dismissible
          dismissLabel={t('shared.dismissAlert')}
          onDismiss={() => setError(null)}
        >
          {error}
        </Alert>
      )}
      {success && (
        <Alert variant="success" className="mb-6" title={success}>
          {t('campaignBuilder.redirecting')}
        </Alert>
      )}

      {/*
        One grid, three bands by the builder container width (builder-layout.md §2.4):
        narrow  < 896 px: stepper / form (stacked), preview behind "Ver preview";
        medium 896–1279: stepper over both columns, then form | preview 301 px (zoom 0.75);
        wide   ≥ 1280 px: steps 13rem | form | preview 399 px (zoom 1).
        Tabs.Root is `contents`, so the stepper and the active step are items of this grid.
      */}
      <div ref={builderRef} className="@container/builder" data-band={band}>
        <div className="grid items-start gap-6 @builder-medium/builder:grid-cols-[minmax(0,1fr)_301px] @builder-wide/builder:grid-cols-[13rem_minmax(0,1fr)_399px]">
          <Tabs
            items={tabItems}
            label={t('campaignBuilder.stepsLabel')}
            value={activeTab}
            onValueChange={changeTab}
            orientation={band === 'wide' ? 'vertical' : 'horizontal'}
            steps
            statusLabels={{ complete: t('campaignBuilder.stepComplete'), error: t('campaignBuilder.stepError') }}
            className="contents"
            listWrapperClassName="@builder-medium/builder:col-span-2 @builder-wide/builder:col-span-1 @builder-wide/builder:sticky @builder-wide/builder:top-24"
          />
          {!isNarrow && <CampaignPreview model={previewModel} variant="panel" band={band} className="self-stretch" />}
        </div>
      </div>
    </PageContainer>
  );
};

/**
 * `/campaigns/new` and `/campaigns/:id/edit`. Creating a campaign needs a confirmed e-mail (the API
 * answers 403 `EMAIL_NOT_CONFIRMED`): on `/campaigns/new` the account is reloaded (`GET /me`, so a
 * confirmation made in another tab counts) and, while unconfirmed, the builder is replaced by
 * `EmailRequiredNotice`. Editing is never blocked. Once the form is shown it is kept (a later 403
 * keeps what was typed and shows the panel notice above it).
 */
const CampaignBuilderPage = () => {
  const { campaignId } = useParams<{ campaignId: string }>();
  const isEditing = !!campaignId;
  const { isAuthenticated, emailConfirmed, loadProfile } = useAuth();
  const [refreshing, setRefreshing] = useState(!isEditing && isAuthenticated);
  const formShownRef = useRef(false);

  useEffect(() => {
    if (isEditing || !isAuthenticated) {
      setRefreshing(false);
      return undefined;
    }
    let cancelled = false;
    setRefreshing(true);
    loadProfile().finally(() => {
      if (!cancelled) setRefreshing(false);
    });
    return () => { cancelled = true; };
    // Once per page (and per sign-in): loadProfile is stable.
  }, [isEditing, isAuthenticated, loadProfile]);

  const blocked = !isEditing && isAuthenticated && !emailConfirmed && !formShownRef.current;

  // After the refresh, the decision is final for this visit.
  useEffect(() => {
    if (!blocked && !refreshing) formShownRef.current = true;
  });

  return blocked ? <EmailRequiredNotice /> : <CampaignBuilder />;
};

export default CampaignBuilderPage;
