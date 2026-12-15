import type {
  CampaignInfo, CampaignInsertInfo, CampaignUpdateInfo,
  CampaignListResult, CampaignGetResult, CampaignDetailResult, StatusResult, CampaignListFilter,
} from '../types/campaign';
import { toBgImageMode, toBgOverlay } from '../types/campaign';
import type { EntryMethod } from '../types/campaignEntry';
import { getApiUrl, getHeaders, handleUnauthorized, panelError, readApiError } from './apiHelpers';
import { graphqlQuery, GRAPHQL_ADMIN } from './graphqlClient';
import { parseSurveyData } from './entrySurvey';
import { CAMPAIGN_BRAND_FIELDS, CAMPAIGN_BRAND_SUMMARY_FIELDS, toCampaignBrand } from './brandTarget';
import { toAccessInfo, toOwnerInfo } from '../types/access';

const API_BASE = `${getApiUrl()}/api/Campaign`;

/** Page size limit configured on the GraphQL server (ModifyPagingOptions.MaxPageSize). */
const MAX_PAGE_SIZE = 50;

interface CampaignServiceConfig {
  onUnauthorized?: () => void;
}

/** Feature 016: owner, role of the user and creator of an admin campaign. */
const CAMPAIGN_ACCESS_FIELDS = `
  createdByUserId
  owner {
    userId
    name
  }
  access {
    role
    canWrite
    canViewPersonalData
  }
`;

/**
 * Campaign fields fragment for GraphQL queries.
 * The schema is single: CampaignPublicType ignores `userId`, `password`, `geoCountries`,
 * `welcomeEmailSubject` and `welcomeEmailBody` on `Campaign` for every query (admin included).
 * Single-campaign queries only (`campaignById` / `campaignBySlug`): lists use `CAMPAIGN_LIST_FIELDS`.
 */
const CAMPAIGN_FIELDS = `
  campaignId
  title
  description
  startTime
  endTime
  status
  nameRequired
  emailRequired
  phoneRequired
  minAge
  bgImage
  topImage
  youtubeUrl
  customCss
  minEntry
  slug
  timezone
  maxEntriesPerUser
  winnerCount
  isPublished
  themePrimaryColor
  themeSecondaryColor
  themeBgColor
  themeFont
  termsUrl
  redirectUrl
  welcomeEmailEnabled
  blockVpn
  requireEmailVerification
  entryType
  totalEntries
  totalParticipants
  viewCount
  gaTrackingId
  fbPixelId
  tiktokPixelId
  gtmId
  brandId
  language
  logoImageUrl
  topImageUrl
  bgImageUrl
  bgImageMode
  bgOverlay
  brand {
    ${CAMPAIGN_BRAND_FIELDS}
  }
  ${CAMPAIGN_ACCESS_FIELDS}
`;

/**
 * Fields of the paginated campaign list (`campaigns(skip, take)`): only what the list page
 * (`Pages/CampaignSearchPage`) shows, with the brand summary. The full `CAMPAIGN_FIELDS` (brand
 * profiles included) exceeded the HotChocolate field cost limit (HC0047, 1071 > 1000) for 50 items.
 */
const CAMPAIGN_LIST_FIELDS = `
  campaignId
  title
  slug
  status
  entryType
  startTime
  endTime
  isPublished
  totalEntries
  totalParticipants
  brandId
  brand {
    ${CAMPAIGN_BRAND_SUMMARY_FIELDS}
  }
  ${CAMPAIGN_ACCESS_FIELDS}
`;

/** Campaign fields asked by `CAMPAIGN_LIST_FIELDS`. */
type CampaignListField =
  | 'campaignId' | 'title' | 'slug' | 'status' | 'entryType' | 'startTime' | 'endTime'
  | 'isPublished' | 'totalEntries' | 'totalParticipants' | 'brandId' | 'brand'
  | 'owner' | 'access' | 'createdByUserId';

/** Entry action fields of admin `campaignById { campaignEntries }` (contracts/entry-methods-api.md §3). */
const CAMPAIGN_ENTRY_FIELDS = `
  entryId
  entryType
  title
  entries
  daily
  mandatory
  unlockAfterPoints
  sortOrder
  targetUrl
  icon
  entryLabel
  instructions
  eventStartAt
  eventEndAt
  referralLimit
  minPreviousCampaigns
  surveyData
  minMentions
  useBrandProfile
`;

/** Fields of CampaignInfo that the GraphQL schema hides. */
type HiddenCampaignField = 'userId' | 'password' | 'geoCountries' | 'welcomeEmailSubject' | 'welcomeEmailBody';

/** `Campaign` as returned by GraphQL. */
interface CampaignNode extends Omit<CampaignInfo, HiddenCampaignField> {}

/** List item (`campaigns { items }`): only the `CAMPAIGN_LIST_FIELDS`. */
type CampaignListNode = Pick<CampaignNode, CampaignListField>;

/**
 * Neutral values of the fields the list does not ask. A list item is for display only: never use
 * it as the base of an update (the builder reads `getFull`).
 */
const CAMPAIGN_LIST_DEFAULTS: Omit<CampaignNode, CampaignListField> = {
  description: '',
  nameRequired: false,
  emailRequired: false,
  phoneRequired: false,
  minAge: null,
  bgImage: '',
  topImage: '',
  youtubeUrl: '',
  customCss: '',
  minEntry: null,
  timezone: null,
  maxEntriesPerUser: null,
  winnerCount: null,
  themePrimaryColor: null,
  themeSecondaryColor: null,
  themeBgColor: null,
  themeFont: null,
  termsUrl: null,
  redirectUrl: null,
  welcomeEmailEnabled: false,
  blockVpn: false,
  requireEmailVerification: false,
  viewCount: 0,
  gaTrackingId: null,
  fbPixelId: null,
  tiktokPixelId: null,
  gtmId: null,
  language: null,
};

/** `CampaignEntry` as returned by admin `campaignById { campaignEntries }`. */
interface CampaignEntryNode {
  entryId: number;
  entryType: number;
  title: string | null;
  entries: number | null;
  daily: boolean | null;
  mandatory: boolean | null;
  unlockAfterPoints: number | null;
  sortOrder: number | null;
  targetUrl: string | null;
  icon: string | null;
  entryLabel?: string | null;
  instructions?: string | null;
  eventStartAt?: string | null;
  eventEndAt?: string | null;
  referralLimit?: number | null;
  minPreviousCampaigns?: number | null;
  /** JSON string `{ questions: [...] }` (survey 46) */
  surveyData?: string | null;
  /** Feature 011: tag friends (55) minimum */
  minMentions?: number | null;
  /** Feature 014: brand profile (`targetUrl` already resolved) */
  useBrandProfile?: boolean | null;
}

/** `campaignById` item: the campaign plus its entry actions. */
interface CampaignWithEntriesNode extends CampaignNode {
  campaignEntries?: CampaignEntryNode[] | null;
}

const toEntryMethod = (node: CampaignEntryNode, campaignId: number): EntryMethod => ({
  entryId: node.entryId,
  campaignId,
  entryType: node.entryType,
  title: node.title ?? '',
  entries: node.entries ?? 0,
  daily: node.daily ?? false,
  mandatory: node.mandatory ?? false,
  unlockAfterPoints: node.unlockAfterPoints ?? 0,
  sortOrder: node.sortOrder ?? 0,
  targetUrl: node.targetUrl ?? null,
  icon: node.icon ?? null,
  // Feature 008 fields; the secret code (`entryValue`) never comes through GraphQL (read it with
  // `campaignEntryService.list`). Absent values stay `undefined`.
  entryLabel: node.entryLabel ?? undefined,
  instructions: node.instructions ?? undefined,
  eventStartAt: node.eventStartAt ?? undefined,
  eventEndAt: node.eventEndAt ?? undefined,
  // Feature 009: `surveyData` is the JSON of `survey_data` (parsed here).
  referralLimit: node.referralLimit ?? undefined,
  minPreviousCampaigns: node.minPreviousCampaigns ?? undefined,
  survey: parseSurveyData(node.surveyData) ?? undefined,
  // Feature 011 (Instagram).
  minMentions: node.minMentions ?? undefined,
  // Feature 014.
  useBrandProfile: node.useBrandProfile ?? undefined,
});

/** Entry actions of a `campaignById` node, sorted by `sortOrder` (ties keep the entryId order). */
const toEntryMethods = (node: CampaignWithEntriesNode): EntryMethod[] =>
  (node.campaignEntries ?? [])
    .map((entry) => toEntryMethod(entry, node.campaignId))
    .sort((a, b) => a.sortOrder - b.sortOrder || a.entryId - b.entryId);

/**
 * Campaign DTO as returned by REST insert/update (Viralt.DTO.Campaign.CampaignInfo):
 * every field is present, but `entryType` is a string.
 */
interface CampaignDto extends Omit<CampaignInfo, 'entryType'> {
  entryType: string | number | null;
}

/** REST body (Viralt.DTO.Campaign.CampaignInfo): `entryType` must be a string. */
interface CampaignRequestBody extends Omit<CampaignInfo, 'entryType'> {
  entryType: string;
}

/** `{ sucesso: false, mensagem }` returned by the API instead of a DTO (e.g. empty body). */
interface FailureBody {
  sucesso?: boolean;
  mensagem?: string | null;
  erros?: string[] | null;
}

const toNumberOrNull = (value: string | number | null | undefined): number | null => {
  if (value === null || value === undefined || value === '') return null;
  const parsed = typeof value === 'number' ? value : Number(value);
  return Number.isFinite(parsed) ? parsed : null;
};

/** GraphQL node → CampaignInfo (hidden fields become null: not readable through GraphQL). */
const fromNode = (node: CampaignNode): CampaignInfo => {
  const campaign: CampaignInfo = {
    ...node,
    userId: null,
    password: null,
    geoCountries: null,
    welcomeEmailSubject: null,
    welcomeEmailBody: null,
  };
  // Feature 014: normalized brand (only when the query brought it).
  if ('brand' in node) campaign.brand = toCampaignBrand(node.brand, node.brandId ?? null);
  return withAccess(campaign);
};

/** Feature 016: normalized `owner`/`access` (missing access = owner, as before teams). */
const withAccess = (campaign: CampaignInfo): CampaignInfo => {
  if (campaign.access) campaign.access = toAccessInfo(campaign.access);
  if (campaign.owner !== undefined) campaign.owner = toOwnerInfo(campaign.owner);
  return campaign;
};

/** List item → CampaignInfo (fields the list does not ask get neutral values; brand summary only). */
const fromListNode = (node: CampaignListNode): CampaignInfo => fromNode({ ...CAMPAIGN_LIST_DEFAULTS, ...node });

/** REST DTO → CampaignInfo (`entryType` back to a number, brand normalized). */
const fromDto = (dto: CampaignDto): CampaignInfo => {
  const campaign: CampaignInfo = { ...dto, entryType: toNumberOrNull(dto.entryType) };
  if ('brand' in dto) campaign.brand = toCampaignBrand(dto.brand, dto.brandId ?? null);
  return withAccess(campaign);
};

/** Builds the full REST body: every DTO field, with `entryType` as a string and counters preserved. */
const toRequestBody = (data: CampaignInsertInfo | CampaignUpdateInfo, campaignId: number): CampaignRequestBody => {
  const update = data as Partial<CampaignUpdateInfo>;
  // Feature 014: `brand` and `canChangeBrand` are read-only (the brand goes by `brandId`).
  // Feature 015 (R7): `logoImage` is obsolete (the logo is the brand logo) and is never sent.
  // Feature 016: `owner`, `access` and `createdByUserId` are read-only too.
  const {
    brand: _brand, canChangeBrand: _canChangeBrand, logoImage: _logoImage, logoImageUrl: _logoImageUrl,
    owner: _owner, access: _access, createdByUserId: _createdBy, ...fields
  } = data as CampaignInsertInfo
    & Partial<Pick<CampaignInfo, 'brand' | 'canChangeBrand' | 'logoImageUrl' | 'owner' | 'access' | 'createdByUserId'>>;
  return {
    ...fields,
    campaignId,
    userId: data.userId ?? 0,
    // 1 = Sorteio, same default as the `campaigns.entry_type` column (1..4, see CampaignStatusBadge).
    entryType: String(data.entryType ?? 1),
    // The update overwrites the whole row: always send the background options (feature 007).
    bgImageMode: toBgImageMode(data.bgImageMode),
    bgOverlay: toBgOverlay(data.bgOverlay),
    // CampaignService.Update maps the whole DTO onto the row: missing counters would reset them to 0.
    totalEntries: update.totalEntries ?? 0,
    totalParticipants: update.totalParticipants ?? 0,
    viewCount: update.viewCount ?? 0,
  };
};

/** Campaign Service — Manages all API operations related to campaigns */
class CampaignService {
  private config: CampaignServiceConfig;

  constructor(config: CampaignServiceConfig = { onUnauthorized: handleUnauthorized }) {
    this.config = config;
  }

  private async handleResponse<T>(response: Response): Promise<T> {
    if (response.status === 401) {
      this.config.onUnauthorized?.();
      throw new Error('Unauthorized');
    }
    if (!response.ok) {
      throw panelError(await readApiError(response));
    }
    return response.json();
  }

  /** Insert/update return the CampaignInfo DTO itself, or a StatusResult on failure. */
  private toGetResult(body: CampaignDto | FailureBody | null): CampaignGetResult {
    const failure = body as FailureBody | null;
    if (!body || failure.sucesso === false || !('campaignId' in body)) {
      return {
        sucesso: false,
        mensagem: failure?.mensagem ?? 'Request failed',
        erros: failure?.erros ?? null,
        campaign: null,
      };
    }
    return { sucesso: true, mensagem: null, erros: null, campaign: fromDto(body as CampaignDto) };
  }

  /**
   * List campaigns (GraphQL `campaigns`, offset paging: `skip`/`take` → `{ items, totalCount }`).
   * Feature 015 (R6): `filter.brandId` restricts the list to one brand on the server
   * (`where: { brandId: { eq } }`), so a brand's older campaigns are not lost beyond the first page.
   */
  async list(take: number, skip: number = 0, filter: CampaignListFilter = {}): Promise<CampaignListResult> {
    const isId = (value: number | null | undefined): value is number =>
      value !== null && value !== undefined && Number.isFinite(value) && value > 0;
    const brandId = filter.brandId ?? null;
    const byBrand = isId(brandId);
    // Feature 016: campaigns of one team owner (`where: { userId: { eq } }`).
    const ownerUserId = filter.ownerUserId ?? null;
    const byOwner = isId(ownerUserId);
    const params = ['$skip: Int!', '$take: Int!'];
    const conditions: string[] = [];
    if (byBrand) {
      params.push('$brandId: Long!');
      conditions.push('brandId: { eq: $brandId }');
    }
    if (byOwner) {
      params.push('$ownerUserId: Long!');
      conditions.push('userId: { eq: $ownerUserId }');
    }
    const name = byBrand && byOwner ? 'ListCampaignsByBrandAndTeam' : byBrand ? 'ListCampaignsByBrand' : byOwner ? 'ListCampaignsByTeam' : 'ListCampaigns';
    const where = conditions.length > 0 ? `, where: { ${conditions.join(', ')} }` : '';
    const query = `
      query ${name}(${params.join(', ')}) {
        campaigns(skip: $skip, take: $take${where}) {
          items {
            ${CAMPAIGN_LIST_FIELDS}
          }
          totalCount
        }
      }
    `;
    const pageSize = Math.min(Math.max(Math.trunc(take) || 1, 1), MAX_PAGE_SIZE);
    const variables: Record<string, number> = { skip: Math.max(0, Math.trunc(skip) || 0), take: pageSize };
    if (byBrand) variables.brandId = brandId;
    if (byOwner) variables.ownerUserId = ownerUserId;
    const data = await graphqlQuery<{ campaigns: { items: CampaignListNode[] | null; totalCount: number } | null }>(
      GRAPHQL_ADMIN, query, variables, true
    );
    const items = data?.campaigns?.items ?? [];
    return {
      sucesso: true, mensagem: null, erros: null,
      campaigns: items.map(fromListNode),
      totalCount: data?.campaigns?.totalCount ?? items.length,
    };
  }

  /**
   * List campaigns of a user. There is no `campaignsByUser` query and `userId` is hidden from the
   * schema, so it cannot be filtered: this returns the same first page as `list` (see report).
   */
  async listByUser(_userId: number): Promise<CampaignListResult> {
    return this.list(MAX_PAGE_SIZE);
  }

  /**
   * Get a campaign by ID with its entry actions (GraphQL `campaignById` is a list: first item or
   * null). `entryMethods` is ordered by `sortOrder` and empty when the campaign is not found.
   */
  async getById(id: number): Promise<CampaignDetailResult> {
    const query = `
      query GetCampaignById($id: Long!) {
        campaignById(id: $id) {
          ${CAMPAIGN_FIELDS}
          campaignEntries {
            ${CAMPAIGN_ENTRY_FIELDS}
          }
        }
      }
    `;
    const data = await graphqlQuery<{ campaignById: CampaignWithEntriesNode[] | null }>(
      GRAPHQL_ADMIN, query, { id }, true
    );
    const node = data?.campaignById?.[0];
    if (!node) return { sucesso: true, mensagem: null, erros: null, campaign: null, entryMethods: [] };

    const campaignFields: CampaignWithEntriesNode = { ...node };
    delete campaignFields.campaignEntries;
    return {
      sucesso: true, mensagem: null, erros: null,
      campaign: fromNode(campaignFields),
      entryMethods: toEntryMethods(node),
    };
  }

  /**
   * Full campaign of the current organizer (REST GET /api/Campaign/get/{id}): every DTO field,
   * including the ones GraphQL hides (`userId`, `password`, `geoCountries`, `welcomeEmailSubject`,
   * `welcomeEmailBody`). Use it as the base of a full update. Another owner's or missing → 404 (throws).
   */
  async getFull(id: number): Promise<CampaignGetResult> {
    const response = await fetch(`${API_BASE}/get/${id}`, {
      method: 'GET', headers: getHeaders(true),
    });
    return this.toGetResult(await this.handleResponse<CampaignDto | FailureBody>(response));
  }

  /** Get a campaign by slug (GraphQL `campaignBySlug` is a list: first item or null) */
  async getBySlug(slug: string): Promise<CampaignGetResult> {
    const query = `
      query GetCampaignBySlug($slug: String!) {
        campaignBySlug(slug: $slug) {
          ${CAMPAIGN_FIELDS}
        }
      }
    `;
    const data = await graphqlQuery<{ campaignBySlug: CampaignNode[] | null }>(
      GRAPHQL_ADMIN, query, { slug }, true
    );
    const node = data?.campaignBySlug?.[0];
    return { sucesso: true, mensagem: null, erros: null, campaign: node ? fromNode(node) : null };
  }

  /** Create a new campaign (REST POST /api/Campaign/insert; the backend sets userId from the session) */
  async insert(data: CampaignInsertInfo): Promise<CampaignGetResult> {
    const response = await fetch(`${API_BASE}/insert`, {
      method: 'POST', headers: getHeaders(true), body: JSON.stringify(toRequestBody(data, 0)),
    });
    return this.toGetResult(await this.handleResponse<CampaignDto | FailureBody>(response));
  }

  /** Update an existing campaign (REST POST /api/Campaign/update; the whole row is overwritten) */
  async update(data: CampaignUpdateInfo): Promise<CampaignGetResult> {
    const response = await fetch(`${API_BASE}/update`, {
      method: 'POST', headers: getHeaders(true), body: JSON.stringify(toRequestBody(data, data.campaignId)),
    });
    return this.toGetResult(await this.handleResponse<CampaignDto | FailureBody>(response));
  }

  /**
   * End a campaign (REST POST /api/Campaign/end/{id}, feature 020): status becomes 3 (Ended), the
   * public page stops accepting participants and shows the winners. Idempotent when already ended;
   * archived → 409 `CAMPAIGN_ARCHIVED`, reader → 403 `ACCESS_WRITE_REQUIRED` (both throw).
   */
  async endCampaign(id: number): Promise<CampaignGetResult> {
    const response = await fetch(`${API_BASE}/end/${id}`, {
      method: 'POST', headers: getHeaders(true),
    });
    return this.toGetResult(await this.handleResponse<CampaignDto | FailureBody>(response));
  }

  /** Delete a campaign by ID (REST DELETE /api/Campaign/delete/{id}) */
  async delete(id: number): Promise<StatusResult> {
    const response = await fetch(`${API_BASE}/delete/${id}`, {
      method: 'DELETE', headers: getHeaders(true),
    });
    return this.handleResponse<StatusResult>(response);
  }
}

export const campaignService = new CampaignService();
export default CampaignService;
