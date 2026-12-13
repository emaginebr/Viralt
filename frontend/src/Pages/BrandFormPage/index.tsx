import { useCallback, useEffect, useMemo, useRef, useState, type FormEvent } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faArrowLeft, faArrowUpRightFromSquare, faEnvelope, faGlobe, faRotateLeft, faRotateRight, faTrashCan,
} from '@fortawesome/free-solid-svg-icons';
import {
  Alert, Button, Card, CardContent, CardDescription, CardHeader, CardTitle, Checkbox, ImageUpload, ImageUploadBrandProvider, Input,
  PageContainer, PageHeader, Skeleton, SkeletonGroup, cn, textLinkClasses,
} from '../../Components/ui';
import Breadcrumb from '../../Components/Breadcrumb';
import EmailRequiredNotice, { BOLD_MARK } from '../../Components/EmailRequiredNotice';
import { brandNetworkName } from '../../Components/BrandNetworkTile';
import { useAuth } from '../../hooks/useAuth';
import { useBrand } from '../../hooks/useBrand';
import { BrandApiError } from '../../Services/brandService';
import { brandErrorCode, brandErrorMessage } from '../../Services/brandErrors';
import {
  fallbackNetworkCatalog, normalizeBrandProfileUrl, withHttpsScheme,
} from '../../Services/brandNetworkCatalog';
import {
  BRAND_EMAIL_MAX, BRAND_NAME_MAX, BRAND_NETWORK_LINK, BRAND_WEBSITE_MAX,
  type BrandCampaignRef, type BrandInfo,
} from '../../types/brand';
import { useBrandDelete } from '../BrandListPage/useBrandDelete';
import BrandProfilesField from './BrandProfilesField';
import BrandLinksField from './BrandLinksField';
import BrandReadOnlyView from './BrandReadOnlyView';
import ReadOnlyNotice from '../../Components/ReadOnlyNotice';
import { PlanLimitNotice, usePlanLimitToast } from '../../Components/PlanLimitNotice';
import TeamOwnerBadge from '../../Components/TeamOwnerBadge';
import { useCurrentUserId } from '../../hooks/useCurrentUserId';
import { accessOf, isOwnItem, isTeamItem } from '../../types/access';
import {
  FIELD_EMAIL, FIELD_NAME, FIELD_WEBSITE, emptyBrandForm, formFromBrand, linkLabelFieldId, linkUrlFieldId,
  nextRowId, profileFieldId, restoreRemoved, toSaveInfo, validateBrandForm, validateEmail, validateLinkLabel,
  validateLinkUrl, validateName, validateProfile, validateWebsite,
  type BrandFormErrors, type BrandFormState, type LinkRow, type ProfileRow,
} from './formModel';

type LoadState = 'loading' | 'ready' | 'notFound' | 'failed';

interface InUseState {
  campaigns: BrandCampaignRef[];
  /** Card that shows the alert: profiles when a social profile was removed, else links. */
  target: 'profiles' | 'links';
}

/** Server refusal shown in the top alert. */
interface TopError {
  title: string;
  lines: string[];
}

const IN_USE_ALERT_ID = 'brand-in-use';
const TOP_ALERT_ID = 'brand-form-errors';
const WAIT_UPLOAD_ID = 'brand-wait-upload';
const SAVED_ALERT_ID = 'brand-saved-builder';

const focusById = (id: string): void => {
  window.setTimeout(() => {
    const element = document.getElementById(id);
    if (!element) return;
    element.focus();
    if (typeof element.scrollIntoView === 'function') element.scrollIntoView({ block: 'center' });
  }, 0);
};

/**
 * `/brands/new` and `/brands/:brandId` (feature 014, docs/design/brands.md §5): name, logo (upload),
 * website, contact e-mail, social profiles (one per network, checked by domain) and up to 10 extra
 * links. `?from=builder` keeps the page after saving (the builder tab reloads its list) and `?add=`
 * opens with an empty row for that network.
 */
const BrandFormPage = () => {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { brandId: brandIdParam } = useParams<{ brandId: string }>();
  const [searchParams] = useSearchParams();
  const fromBuilder = searchParams.get('from') === 'builder';
  const addParam = Number(searchParams.get('add'));
  const { isAuthenticated, emailConfirmed, loadProfile } = useAuth();
  const {
    count, max, loaded: listLoaded, networks, loadBrands, loadNetworks, getBrandById, insertBrand, updateBrand,
  } = useBrand();

  const userId = useCurrentUserId();
  const showPlanLimitToast = usePlanLimitToast();
  const routeBrandId = brandIdParam ? Number(brandIdParam) : null;
  /** Brand created on this page from the builder: later saves are updates. */
  const [createdId, setCreatedId] = useState<number | null>(null);
  const brandId = routeBrandId ?? createdId;
  const isNew = routeBrandId === null;

  const [loadState, setLoadState] = useState<LoadState>(isNew ? 'ready' : 'loading');
  const [brand, setBrand] = useState<BrandInfo | null>(null);
  const [form, setForm] = useState<BrandFormState>(emptyBrandForm);
  /** Rows of the last loaded/saved state ("Desfazer remoção"). */
  const [savedRows, setSavedRows] = useState<{ profiles: ProfileRow[]; links: LinkRow[] }>({ profiles: [], links: [] });
  const [errors, setErrors] = useState<BrandFormErrors>({});
  const [showSummary, setShowSummary] = useState<boolean>(false);
  const [topError, setTopError] = useState<TopError | null>(null);
  const [inUse, setInUse] = useState<InUseState | null>(null);
  const [saving, setSaving] = useState<boolean>(false);
  const [uploads, setUploads] = useState<number>(0);
  const [announcement, setAnnouncement] = useState<string>('');
  const [savedFromBuilder, setSavedFromBuilder] = useState<boolean>(false);
  /** 403 EMAIL_NOT_CONFIRMED on submit: the notice replaces the form until GET /me answers. */
  const [emailRefused, setEmailRefused] = useState<boolean>(false);
  const [listFailed, setListFailed] = useState<boolean>(false);
  const brandAccess = accessOf(brand);

  const profilesAddRef = useRef<HTMLButtonElement>(null);
  const linksAddRef = useRef<HTMLButtonElement>(null);
  const submittingRef = useRef<boolean>(false);
  const addParamDoneRef = useRef<boolean>(false);
  const pageRef = useRef<HTMLDivElement>(null);

  const catalog = useMemo(() => (networks.length > 0 ? networks : fallbackNetworkCatalog()), [networks]);
  const nameOf = useCallback(
    (network: number): string => brandNetworkName(t, network, catalog.find((item) => item.network === network)?.name),
    [catalog, t],
  );

  // --- Loading ---

  useEffect(() => { void loadNetworks(); }, [loadNetworks]);

  // New brand: the limit (count/max) and a fresh account state (e-mail confirmed in another tab).
  useEffect(() => {
    if (!isNew) return;
    loadBrands().catch(() => setListFailed(true));
    if (isAuthenticated) void loadProfile();
    // Once per page: the functions are stable.
  }, [isNew, isAuthenticated, loadBrands, loadProfile]);

  const applyBrand = useCallback((value: BrandInfo): void => {
    const next = formFromBrand(value);
    setBrand(value);
    setForm(next);
    setSavedRows({ profiles: next.profiles, links: next.links });
  }, []);

  const loadBrand = useCallback(async (): Promise<void> => {
    if (routeBrandId === null) return;
    if (!Number.isFinite(routeBrandId) || routeBrandId <= 0) {
      setLoadState('notFound');
      return;
    }
    setLoadState('loading');
    try {
      const result = await getBrandById(routeBrandId);
      if (!result.sucesso || !result.brand) {
        setLoadState('notFound');
        return;
      }
      applyBrand(result.brand);
      setLoadState('ready');
    } catch (err) {
      const status = err instanceof BrandApiError ? err.status : 0;
      setLoadState(status === 404 || brandErrorCode(err) === 'BRAND_NOT_FOUND' ? 'notFound' : 'failed');
    }
  }, [routeBrandId, getBrandById, applyBrand]);

  useEffect(() => { void loadBrand(); }, [loadBrand]);

  useEffect(() => {
    const site = import.meta.env.VITE_WEBSITE_NAME || 'Viralt';
    const title = isNew && createdId === null ? t('brands.form.newTitle') : (brand?.name || t('brands.form.editTitle'));
    document.title = `${title} | ${site}`;
  }, [t, isNew, createdId, brand]);

  // --- Focus helpers ---

  const announce = (text: string): void => {
    setAnnouncement('');
    window.setTimeout(() => setAnnouncement(text), 50);
  };

  // --- Field updates ---

  const update = (patch: Partial<BrandFormState>): void => setForm((prev) => ({ ...prev, ...patch }));

  const setFieldError = (id: string, message: string | null): void => {
    setErrors((prev) => {
      if (!message && !(id in prev)) return prev;
      const next = { ...prev };
      if (message) next[id] = message;
      else delete next[id];
      return next;
    });
  };

  /** While typing, a field with an error is revalidated (the error goes away as soon as it is fixed). */
  const revalidateIfShown = (id: string, message: string | null): void => {
    if (id in errors) setFieldError(id, message);
  };

  const addProfile = (network: number): void => {
    const row: ProfileRow = { rowId: nextRowId(), network, url: '' };
    setForm((prev) => ({ ...prev, profiles: [...prev.profiles, row] }));
    announce(t('brands.form.profiles.added', { network: nameOf(network) }));
    focusById(profileFieldId(row.rowId));
  };

  const removeProfile = (rowId: string): void => {
    const index = form.profiles.findIndex((row) => row.rowId === rowId);
    if (index < 0) return;
    const removed = form.profiles[index];
    const rest = form.profiles.filter((row) => row.rowId !== rowId);
    setForm((prev) => ({ ...prev, profiles: prev.profiles.filter((row) => row.rowId !== rowId) }));
    setFieldError(profileFieldId(rowId), null);
    announce(t('brands.form.profiles.removed', { network: nameOf(removed.network) }));
    const neighbor = rest[index] ?? rest[index - 1];
    if (neighbor) focusById(profileFieldId(neighbor.rowId));
    else window.setTimeout(() => profilesAddRef.current?.focus(), 0);
  };

  const changeProfileUrl = (rowId: string, url: string): void => {
    setForm((prev) => ({ ...prev, profiles: prev.profiles.map((row) => (row.rowId === rowId ? { ...row, url } : row)) }));
    const row = form.profiles.find((item) => item.rowId === rowId);
    if (row) revalidateIfShown(profileFieldId(rowId), validateProfile(t, { ...row, url }, catalog));
  };

  const blurProfile = (rowId: string): void => {
    const row = form.profiles.find((item) => item.rowId === rowId);
    if (!row) return;
    const normalized = normalizeBrandProfileUrl(row.network, row.url);
    if (normalized !== row.url) {
      setForm((prev) => ({
        ...prev,
        profiles: prev.profiles.map((item) => (item.rowId === rowId ? { ...item, url: normalized } : item)),
      }));
      if (row.url.trim() && normalized !== row.url.trim()) {
        announce(t('brands.form.profiles.normalized', { url: normalized }));
      }
    }
    // An empty new row only shows its error on submit.
    if (normalized.trim()) setFieldError(profileFieldId(rowId), validateProfile(t, { ...row, url: normalized }, catalog));
  };

  const addLink = (): void => {
    const row: LinkRow = { rowId: nextRowId(), label: '', url: '' };
    setForm((prev) => ({ ...prev, links: [...prev.links, row] }));
    announce(t('brands.form.links.added'));
    focusById(linkLabelFieldId(row.rowId));
  };

  const removeLink = (rowId: string): void => {
    const index = form.links.findIndex((row) => row.rowId === rowId);
    if (index < 0) return;
    const removed = form.links[index];
    const rest = form.links.filter((row) => row.rowId !== rowId);
    setForm((prev) => ({ ...prev, links: prev.links.filter((row) => row.rowId !== rowId) }));
    setFieldError(linkLabelFieldId(rowId), null);
    setFieldError(linkUrlFieldId(rowId), null);
    announce(t('brands.form.links.removed', { label: removed.label.trim() || String(index + 1) }));
    const neighbor = rest[index] ?? rest[index - 1];
    if (neighbor) focusById(linkLabelFieldId(neighbor.rowId));
    else window.setTimeout(() => linksAddRef.current?.focus(), 0);
  };

  const changeLink = (rowId: string, field: 'label' | 'url', value: string): void => {
    setForm((prev) => ({
      ...prev,
      links: prev.links.map((row) => (row.rowId === rowId ? { ...row, [field]: value } : row)),
    }));
    if (field === 'label') revalidateIfShown(linkLabelFieldId(rowId), validateLinkLabel(t, value));
    else revalidateIfShown(linkUrlFieldId(rowId), validateLinkUrl(t, value));
  };

  const blurLink = (rowId: string, field: 'label' | 'url'): void => {
    const row = form.links.find((item) => item.rowId === rowId);
    if (!row) return;
    if (field === 'label') {
      if (row.label.trim()) setFieldError(linkLabelFieldId(rowId), validateLinkLabel(t, row.label));
      return;
    }
    const value = withHttpsScheme(row.url);
    if (value !== row.url) changeLink(rowId, 'url', value);
    if (value.trim()) setFieldError(linkUrlFieldId(rowId), validateLinkUrl(t, value));
  };

  const undoRemoval = (): void => {
    const profiles = restoreRemoved(form.profiles, savedRows.profiles, (a, b) => a.network === b.network);
    const links = restoreRemoved(form.links, savedRows.links, (a, b) => a.url === b.url && a.label === b.label);
    setForm((prev) => ({ ...prev, profiles: profiles.rows, links: links.rows }));
    setInUse(null);
    const first = profiles.restored[0];
    if (first) focusById(profileFieldId(first.rowId));
    else if (links.restored[0]) focusById(linkLabelFieldId(links.restored[0].rowId));
  };

  // `?add={network}` (shortcut of the builder): an empty row for that network, focused.
  useEffect(() => {
    if (addParamDoneRef.current || loadState !== 'ready') return;
    if (!Number.isInteger(addParam) || addParam <= 0 || addParam === BRAND_NETWORK_LINK) return;
    if (!catalog.some((item) => item.network === addParam)) return;
    addParamDoneRef.current = true;
    const existing = form.profiles.find((row) => row.network === addParam);
    if (existing) {
      focusById(profileFieldId(existing.rowId));
      return;
    }
    const row: ProfileRow = { rowId: nextRowId(), network: addParam, url: '' };
    setForm((prev) => ({ ...prev, profiles: [...prev.profiles, row] }));
    focusById(profileFieldId(row.rowId));
  }, [addParam, catalog, form.profiles, loadState]);

  // --- Submit ---

  const handleServerError = async (err: unknown): Promise<void> => {
    const code = brandErrorCode(err);
    // Feature 017: brand limit of the plan → toast with "Ver planos" + refresh count/max.
    if (showPlanLimitToast(err)) {
      loadBrands().catch(() => { /* keeps the current count */ });
      return;
    }
    if (code === 'EMAIL_NOT_CONFIRMED') {
      setEmailRefused(true);
      await loadProfile();
      setEmailRefused(false);
      return;
    }
    if (code === 'BRAND_NOT_FOUND') {
      setLoadState('notFound');
      return;
    }
    if (code === 'ACCESS_WRITE_REQUIRED') {
      // Permission removed while editing: say so and reload the access (→ read-only view).
      toast.error(t('access.errors.ACCESS_WRITE_REQUIRED'));
      await loadBrand();
      return;
    }
    if (code === 'BRAND_PROFILE_IN_USE') {
      const campaigns = err instanceof BrandApiError ? err.campaigns : [];
      const removedSocial = savedRows.profiles.some(
        (saved) => !form.profiles.some((row) => row.network === saved.network),
      );
      setInUse({ campaigns, target: removedSocial || savedRows.links.length === 0 ? 'profiles' : 'links' });
      focusById(IN_USE_ALERT_ID);
      return;
    }
    const lines = code === null && err instanceof BrandApiError && err.erros && err.erros.length > 0 ? err.erros : [];
    setTopError({
      title: lines.length > 0 ? t('brands.form.fixErrors') : brandErrorMessage(t, err, { max }),
      lines,
    });
    focusById(TOP_ALERT_ID);
  };

  const handleSubmit = async (event: FormEvent<HTMLFormElement>): Promise<void> => {
    event.preventDefault();
    if (submittingRef.current || uploads > 0) return;

    // Last-chance normalization (blur may not have run, e.g. Enter in the field).
    const normalized: BrandFormState = {
      ...form,
      websiteUrl: withHttpsScheme(form.websiteUrl),
      profiles: form.profiles.map((row) => ({ ...row, url: normalizeBrandProfileUrl(row.network, row.url) })),
      links: form.links.map((row) => ({ ...row, url: withHttpsScheme(row.url) })),
    };
    setForm(normalized);

    const found = validateBrandForm(t, normalized, catalog);
    setErrors(found);
    setTopError(null);
    const ids = Object.keys(found);
    if (ids.length > 0) {
      setShowSummary(true);
      focusById(ids[0]);
      return;
    }
    setShowSummary(false);

    submittingRef.current = true;
    setSaving(true);
    try {
      const data = toSaveInfo(normalized);
      const result = brandId === null ? await insertBrand(data) : await updateBrand({ ...data, brandId });
      if (!result.sucesso || !result.brand) {
        setTopError({ title: result.mensagem || t('brands.errors.generic'), lines: result.erros ?? [] });
        focusById(TOP_ALERT_ID);
        return;
      }
      setInUse(null);
      toast.success(t('brands.form.saved'));
      if (brandId === null && !fromBuilder) {
        navigate('/brands');
        return;
      }
      applyBrand(result.brand);
      if (brandId === null) setCreatedId(result.brand.brandId);
      if (fromBuilder) {
        setSavedFromBuilder(true);
        focusById(SAVED_ALERT_ID);
      }
    } catch (err) {
      await handleServerError(err);
    } finally {
      submittingRef.current = false;
      setSaving(false);
    }
  };

  const handleCancel = (): void => {
    if (fromBuilder) {
      window.close();
      // Tabs not opened by a script cannot be closed: go to the list instead.
      window.setTimeout(() => { if (!window.closed) navigate('/brands'); }, 100);
      return;
    }
    navigate('/brands');
  };

  const { requestDelete, modal: deleteModal } = useBrandDelete({
    onDeleted: () => navigate('/brands'),
    onStale: () => { void loadBrand(); },
  });

  // --- Render ---

  const pageTitle = isNew && createdId === null ? t('brands.form.newTitle') : t('brands.form.editTitle');
  const breadcrumb = (
    <Breadcrumb
      className="mb-1"
      items={[
        { label: t('brands.title'), to: '/brands' },
        { label: isNew && createdId === null ? t('brands.form.newTitle') : (brand?.name || t('brands.form.editTitle')) },
      ]}
    />
  );

  const backButton = (
    <Button asChild variant="outline" leftIcon={<FontAwesomeIcon icon={faArrowLeft} aria-hidden="true" />}>
      <Link to="/brands">{t('brands.form.back')}</Link>
    </Button>
  );

  const emailBlocked = isNew && createdId === null && isAuthenticated && (!emailConfirmed || emailRefused);
  if (emailBlocked) {
    return (
      <EmailRequiredNotice
        idPrefix="brand-ecn"
        pageTitle={t('brands.form.newTitle')}
        breadcrumbItems={[{ label: t('brands.title'), to: '/brands' }]}
        description={t('brands.emailRequired.description')}
        title={t('brands.emailRequired.title')}
        text={t('brands.emailRequired.text', { email: BOLD_MARK })}
        backTo="/brands"
        backLabel={t('brands.form.back')}
        checkTexts={{
          checkAgain: t('brands.emailRequired.checkAgain'),
          checking: t('brands.emailRequired.checking'),
          stillPending: t('brands.emailRequired.stillPending'),
          checkFailed: t('brands.emailRequired.checkFailed'),
        }}
      />
    );
  }

  if (loadState === 'loading') {
    return (
      <PageContainer>
        <div className="mx-auto w-full max-w-3xl">
          <PageHeader breadcrumb={breadcrumb} title={<Skeleton className="h-8 w-48" />} />
          <SkeletonGroup label={t('brands.form.loading')} className="flex flex-col gap-6">
            {[0, 1, 2, 3].map((key) => <Skeleton key={key} className="h-40 rounded-lg" />)}
          </SkeletonGroup>
        </div>
      </PageContainer>
    );
  }

  if (loadState === 'notFound' || loadState === 'failed') {
    return (
      <PageContainer>
        <div className="mx-auto w-full max-w-3xl">
          <PageHeader breadcrumb={breadcrumb} title={t('brands.form.editTitle')} />
          {loadState === 'notFound' ? (
            <Alert variant="warning" action={backButton}>{t('brands.form.notFound')}</Alert>
          ) : (
            <Alert
              variant="danger"
              action={(
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => { void loadBrand(); }}
                  leftIcon={<FontAwesomeIcon icon={faRotateRight} aria-hidden="true" />}
                >
                  {t('brands.retry')}
                </Button>
              )}
            >
              {t('brands.form.loadFailed')}
            </Alert>
          )}
        </div>
      </PageContainer>
    );
  }

  // `/brands/new` at the limit: no form, the reason and the way back.
  // Feature 017: `max` is the plan limit (null = unlimited).
  if (isNew && createdId === null && listLoaded && !listFailed && max !== null && count >= max) {
    return (
      <PageContainer>
        <div className="mx-auto flex w-full max-w-3xl flex-col gap-4">
          <PageHeader breadcrumb={breadcrumb} title={pageTitle} />
          <PlanLimitNotice limit="brands" max={max} />
          <div>{backButton}</div>
        </div>
      </PageContainer>
    );
  }

  // Feature 016 (teams.md §6.3): team brand without write permission → read-only view.
  if (brand && !brandAccess.canWrite) {
    return (
      <PageContainer>
        <div ref={pageRef} className="mx-auto w-full max-w-3xl">
          <PageHeader breadcrumb={breadcrumb} title={brand.name} actions={backButton} />
          <ReadOnlyNotice ownerName={brand.owner?.name} className="mb-6" />
          <BrandReadOnlyView brand={brand} nameOf={nameOf} />
        </div>
      </PageContainer>
    );
  }

  const emailFilled = form.contactEmail.trim().length > 0;
  const errorIds = Object.keys(errors);
  const summaryLabel = (id: string): string => {
    if (id === FIELD_NAME) return t('brands.form.name');
    if (id === FIELD_WEBSITE) return t('brands.form.website');
    if (id === FIELD_EMAIL) return t('brands.form.contactEmail');
    const profile = form.profiles.find((row) => profileFieldId(row.rowId) === id);
    if (profile) return nameOf(profile.network);
    const linkIndex = form.links.findIndex((row) => linkLabelFieldId(row.rowId) === id || linkUrlFieldId(row.rowId) === id);
    if (linkIndex >= 0) {
      const row = form.links[linkIndex];
      const part = linkLabelFieldId(row.rowId) === id ? t('brands.form.links.label') : t('brands.form.links.url');
      return `${t('brands.form.links.title')} ${linkIndex + 1}: ${part}`;
    }
    return id;
  };

  const inUseAlert = inUse && (
    <Alert
      id={IN_USE_ALERT_ID}
      tabIndex={-1}
      variant="danger"
      title={t('brands.form.profiles.inUse.title')}
      action={(
        <Button
          variant="outline"
          size="sm"
          onClick={undoRemoval}
          leftIcon={<FontAwesomeIcon icon={faRotateLeft} aria-hidden="true" />}
        >
          {t('brands.form.profiles.inUse.undo')}
        </Button>
      )}
    >
      <p>{t('brands.form.profiles.inUse.text')}</p>
      {inUse.campaigns.length > 0 && (
        <ul className="mt-2 flex flex-col">
          {inUse.campaigns.map((campaign) => (
            <li key={campaign.campaignId}>
              <a
                href={`/campaigns/${campaign.campaignId}/edit`}
                target="_blank"
                rel="noopener"
                className={cn(textLinkClasses, 'gap-2')}
              >
                {campaign.title || `#${campaign.campaignId}`}
                <FontAwesomeIcon icon={faArrowUpRightFromSquare} className="text-xs" aria-hidden="true" />
                <span className="sr-only">{t('shared.opensNewTab')}</span>
              </a>
            </li>
          ))}
        </ul>
      )}
    </Alert>
  );

  const nameHint = (
    <span className="flex flex-wrap justify-between gap-x-3">
      <span>{t('brands.form.nameHint')}</span>
      <span className="text-xs tabular-nums" aria-live="off">
        {t('brands.form.nameCounter', { count: form.name.length })}
      </span>
    </span>
  );

  return (
    <PageContainer>
      <div ref={pageRef} className="mx-auto w-full max-w-3xl">
        <PageHeader breadcrumb={breadcrumb} title={pageTitle} description={t('brands.form.description')} />

        {brand && isTeamItem(brand, userId) && <TeamOwnerBadge item={brand} className="-mt-2 mb-6" />}

        {savedFromBuilder && (
          <Alert id={SAVED_ALERT_ID} tabIndex={-1} variant="success" className="mb-6">
            {t('brands.form.savedFromBuilder')}
          </Alert>
        )}

        <form noValidate onSubmit={(event) => { void handleSubmit(event); }} aria-busy={saving || undefined} className="flex flex-col gap-6">
          {showSummary && errorIds.length > 0 && (
            <Alert variant="danger" title={t('brands.form.fixErrors')}>
              <ul className="flex flex-col">
                {errorIds.map((id) => (
                  <li key={id}>
                    <a
                      href={`#${id}`}
                      className={textLinkClasses}
                      onClick={(event) => { event.preventDefault(); focusById(id); }}
                    >
                      {summaryLabel(id)}
                    </a>
                  </li>
                ))}
              </ul>
            </Alert>
          )}

          {topError && (
            <Alert id={TOP_ALERT_ID} tabIndex={-1} variant="danger" title={topError.title}>
              {topError.lines.length > 0 && (
                <ul className="list-disc pl-5">
                  {topError.lines.map((line, index) => <li key={index}>{line}</li>)}
                </ul>
              )}
            </Alert>
          )}

          <Card as="section" aria-labelledby="brand-identity-title">
            <CardHeader className="flex-col gap-1">
              <CardTitle as="h2" id="brand-identity-title">{t('brands.form.identity.title')}</CardTitle>
            </CardHeader>
            <CardContent className="flex flex-col gap-5">
              <Input
                id={FIELD_NAME}
                label={t('brands.form.name')}
                aria-required="true"
                maxLength={BRAND_NAME_MAX}
                autoComplete="organization"
                value={form.name}
                hint={nameHint}
                error={errors[FIELD_NAME]}
                onChange={(event) => {
                  update({ name: event.target.value });
                  revalidateIfShown(FIELD_NAME, validateName(t, event.target.value));
                }}
                onBlur={() => { if (form.name.trim() || FIELD_NAME in errors) setFieldError(FIELD_NAME, validateName(t, form.name)); }}
              />
              {/* Feature 016: the logo of a team brand goes to the brand owner's folder. */}
              <ImageUploadBrandProvider value={brandId}>
                <ImageUpload
                  id="brand-logo"
                  label={t('brands.form.logo')}
                  hint={t('brands.form.logoHint')}
                  aspect="logo"
                  value={form.logo}
                  onChange={(value) => update({ logo: value })}
                  onUploadingChange={(uploading) => setUploads((prev) => Math.max(0, prev + (uploading ? 1 : -1)))}
                />
              </ImageUploadBrandProvider>
            </CardContent>
          </Card>

          <Card as="section" aria-labelledby="brand-contact-title">
            <CardHeader className="flex-col gap-1">
              <CardTitle as="h2" id="brand-contact-title">{t('brands.form.contact.title')}</CardTitle>
            </CardHeader>
            <CardContent className="flex flex-col gap-5">
              <Input
                id={FIELD_WEBSITE}
                label={<>{t('brands.form.website')} <span className="font-normal text-muted-foreground">{t('shared.optional')}</span></>}
                type="url"
                inputMode="url"
                autoComplete="url"
                maxLength={BRAND_WEBSITE_MAX}
                placeholder="https://"
                leftIcon={<FontAwesomeIcon icon={faGlobe} />}
                className="font-mono"
                value={form.websiteUrl}
                hint={t('brands.form.websiteHint')}
                error={errors[FIELD_WEBSITE]}
                onChange={(event) => {
                  update({ websiteUrl: event.target.value });
                  revalidateIfShown(FIELD_WEBSITE, validateWebsite(t, event.target.value));
                }}
                onBlur={() => {
                  const value = withHttpsScheme(form.websiteUrl);
                  if (value !== form.websiteUrl) update({ websiteUrl: value });
                  setFieldError(FIELD_WEBSITE, validateWebsite(t, value));
                }}
              />
              <Input
                id={FIELD_EMAIL}
                label={<>{t('brands.form.contactEmail')} <span className="font-normal text-muted-foreground">{t('shared.optional')}</span></>}
                type="email"
                autoComplete="email"
                maxLength={BRAND_EMAIL_MAX}
                leftIcon={<FontAwesomeIcon icon={faEnvelope} />}
                value={form.contactEmail}
                hint={t('brands.form.contactEmailHint')}
                error={errors[FIELD_EMAIL]}
                onChange={(event) => {
                  const value = event.target.value;
                  update({ contactEmail: value, ...(value.trim() ? {} : { showContactEmail: false }) });
                  revalidateIfShown(FIELD_EMAIL, validateEmail(t, value));
                }}
                onBlur={() => setFieldError(FIELD_EMAIL, validateEmail(t, form.contactEmail))}
              />
              <Checkbox
                id="brand-show-email"
                label={t('brands.form.showContactEmail')}
                description={emailFilled ? t('brands.form.showContactEmailHint') : t('brands.form.showContactEmailDisabled')}
                checked={emailFilled && form.showContactEmail}
                disabled={!emailFilled}
                onChange={(event) => update({ showContactEmail: event.target.checked })}
              />
            </CardContent>
          </Card>

          <Card as="section" aria-labelledby="brand-profiles-title">
            <CardHeader className="flex-col gap-1">
              <CardTitle as="h2" id="brand-profiles-title">{t('brands.form.profiles.title')}</CardTitle>
              <CardDescription>{t('brands.form.profiles.description')}</CardDescription>
            </CardHeader>
            <CardContent className="flex flex-col gap-4">
              {inUse?.target === 'profiles' && inUseAlert}
              <BrandProfilesField
                rows={form.profiles}
                catalog={catalog}
                errors={errors}
                onChangeUrl={changeProfileUrl}
                onBlurUrl={blurProfile}
                onAdd={addProfile}
                onRemove={removeProfile}
                addButtonRef={profilesAddRef}
              />
            </CardContent>
          </Card>

          <Card as="section" aria-labelledby="brand-links-title">
            <CardHeader className="flex-col gap-1">
              <CardTitle as="h2" id="brand-links-title">{t('brands.form.links.title')}</CardTitle>
              <CardDescription>{t('brands.form.links.description')}</CardDescription>
            </CardHeader>
            <CardContent className="flex flex-col gap-4">
              {inUse?.target === 'links' && inUseAlert}
              <BrandLinksField
                rows={form.links}
                errors={errors}
                onChange={changeLink}
                onBlur={blurLink}
                onAdd={addLink}
                onRemove={removeLink}
                addButtonRef={linksAddRef}
              />
            </CardContent>
          </Card>

          <div className="flex flex-col gap-2">
            <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
              <Button variant="outline" onClick={handleCancel}>
                {fromBuilder && savedFromBuilder ? t('brands.form.close') : t('brands.form.cancel')}
              </Button>
              <Button
                variant="primary"
                type="submit"
                loading={saving}
                loadingText={t('brands.form.saving')}
                aria-disabled={uploads > 0 || undefined}
                aria-describedby={uploads > 0 ? WAIT_UPLOAD_ID : undefined}
              >
                {t('brands.form.save')}
              </Button>
            </div>
            {uploads > 0 && (
              <p id={WAIT_UPLOAD_ID} className="text-right text-sm text-muted-foreground">
                {t('brands.form.waitUpload')}
              </p>
            )}
          </div>
        </form>

        {/* Feature 016: only the owner deletes a brand, even a member with write permission. */}
        {brandId !== null && brand && isOwnItem(brand, userId) && (
          <div className="mt-6 border-t border-border pt-6">
            <Button
              variant="ghost"
              className="text-danger"
              onClick={() => { void requestDelete(brand); }}
              leftIcon={<FontAwesomeIcon icon={faTrashCan} aria-hidden="true" />}
            >
              {t('brands.card.delete')}
            </Button>
          </div>
        )}

        <p className="sr-only" aria-live="polite">{announcement}</p>
      </div>
      {deleteModal}
    </PageContainer>
  );
};

export default BrandFormPage;
