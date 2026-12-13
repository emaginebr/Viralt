import type {
  EntryMethod, EntryMethodInsertInfo, EntryMethodUpdateInfo, EntryMethodReorderItem,
  EntryMethodGetResult, EntryMethodStatusResult, EntryMethodListResult,
} from '../types/campaignEntry';
import { ApiError, getApiUrl, getHeaders, handleUnauthorized, panelError, toErrorNetwork, toPlanLimitInfo } from './apiHelpers';
import { normalizeSurveyForSave, parseSurveyData } from './entrySurvey';

const API_BASE = `${getApiUrl()}/api/CampaignEntry`;

interface CampaignEntryServiceConfig {
  onUnauthorized?: () => void;
}

/**
 * `CampaignEntryDefinitionInfo` as returned by REST insert/update/list (organizer only: it carries
 * the secret code in `entryValue`). Fields the panel does not edit (`externalProvider`…) may come
 * along and are ignored.
 */
interface EntryMethodDto {
  entryId: number;
  campaignId: number;
  entryType: number;
  title: string | null;
  entries: number;
  daily: boolean;
  mandatory: boolean;
  unlockAfterPoints?: number | null;
  sortOrder: number;
  targetUrl: string | null;
  icon: string | null;
  entryLabel?: string | null;
  entryValue?: string | null;
  instructions?: string | null;
  eventStartAt?: string | null;
  eventEndAt?: string | null;
  referralLimit?: number | null;
  minPreviousCampaigns?: number | null;
  /** Survey (46) as an object (`EntrySurveyInfo`) */
  survey?: unknown;
  /** Feature 011: tag friends (55) minimum; null on the other types */
  minMentions?: number | null;
  /** Feature 011: completions by status (list of the owner only) */
  stats?: { approved?: number | null; pending?: number | null; rejected?: number | null } | null;
  /** Feature 014: the task uses the brand profile; `targetUrl` comes resolved */
  useBrandProfile?: boolean | null;
}

/** REST body (`CampaignEntryDefinitionInfo`, contracts/entry-methods-api.md §1). */
interface EntryMethodRequestBody extends EntryMethodInsertInfo {
  entryId: number;
}

/** `{ sucesso: false, mensagem, erros }` (StatusResult) or ASP.NET ProblemDetails (`title`, `errors`). */
interface FailureBody {
  sucesso?: boolean;
  mensagem?: string | null;
  erros?: string[] | null;
  title?: string | null;
  errors?: Record<string, string[] | string> | null;
  /** Feature 014: `BRAND_PROFILE_MISSING`, `URL_NOT_FROM_BRAND`… */
  code?: unknown;
  /** Feature 014: network of `BRAND_PROFILE_MISSING` (null = brand website) */
  network?: unknown;
}

/** Joins `mensagem` and `erros` into one readable message ("Método de pontuar inválido: a; b"). */
export const describeFailure = (mensagem: string | null | undefined, erros: string[] | null | undefined): string => {
  const details = (erros ?? []).filter((item) => !!item && item.trim().length > 0);
  const head = mensagem?.trim() ?? '';
  if (details.length === 0) return head;
  const tail = details.join('; ');
  return head ? `${head}: ${tail}` : tail;
};

/** Error of a non-2xx response with a useful message: `mensagem` + every item of `erros`. */
const readEntryApiError = async (response: Response): Promise<ApiError> => {
  let text = '';
  try {
    text = await response.text();
  } catch {
    /* no body */
  }
  const fallback = response.statusText || 'Request failed';
  if (!text) return new ApiError(response.status, fallback);
  try {
    const body = JSON.parse(text) as FailureBody;
    if (body && typeof body === 'object') {
      if (body.mensagem || Array.isArray(body.erros)) {
        const erros = Array.isArray(body.erros) ? body.erros : null;
        // Feature 014: the brand refusals keep their `code` (and `network`) for the task field.
        const code = typeof body.code === 'string' && body.code ? body.code : null;
        return new ApiError(
          response.status,
          describeFailure(body.mensagem, erros) || fallback,
          erros,
          code,
          null,
          toErrorNetwork(body.network),
          // Feature 017: 403 `PLAN_LIMIT_REACHED` (`limit: social`).
          toPlanLimitInfo(body as unknown as Record<string, unknown>),
        );
      }
      if (body.errors && typeof body.errors === 'object') {
        // Model binding 400 (ProblemDetails): `{ title, errors: { field: [messages] } }`.
        const erros = Object.entries(body.errors).flatMap(([field, value]) =>
          (Array.isArray(value) ? value : [value]).map((message) => (field ? `${field}: ${message}` : message)));
        return new ApiError(response.status, describeFailure(body.title, erros) || fallback, erros);
      }
    }
  } catch {
    /* plain-text body */
  }
  return new ApiError(response.status, text);
};

const fromDto = (dto: EntryMethodDto): EntryMethod => ({
  entryId: dto.entryId,
  campaignId: dto.campaignId,
  entryType: dto.entryType,
  title: dto.title ?? '',
  entries: dto.entries ?? 0,
  daily: dto.daily ?? false,
  mandatory: dto.mandatory ?? false,
  unlockAfterPoints: dto.unlockAfterPoints ?? 0,
  sortOrder: dto.sortOrder ?? 0,
  targetUrl: dto.targetUrl ?? null,
  icon: dto.icon ?? null,
  entryLabel: dto.entryLabel ?? null,
  entryValue: dto.entryValue ?? null,
  instructions: dto.instructions ?? null,
  eventStartAt: dto.eventStartAt ?? null,
  eventEndAt: dto.eventEndAt ?? null,
  referralLimit: dto.referralLimit ?? null,
  minPreviousCampaigns: dto.minPreviousCampaigns ?? null,
  survey: parseSurveyData(dto.survey),
  minMentions: dto.minMentions ?? null,
  stats: dto.stats
    ? { approved: dto.stats.approved ?? 0, pending: dto.stats.pending ?? 0, rejected: dto.stats.rejected ?? 0 }
    : null,
  // Feature 014: absent on older payloads (legacy task = content link).
  useBrandProfile: dto.useBrandProfile ?? undefined,
});

const bySortOrder = (a: EntryMethod, b: EntryMethod): number => a.sortOrder - b.sortOrder || a.entryId - b.entryId;

const toRequestBody = (data: EntryMethodInsertInfo | EntryMethodUpdateInfo, entryId: number): EntryMethodRequestBody => ({
  entryId,
  campaignId: data.campaignId,
  entryType: data.entryType,
  title: data.title,
  entries: data.entries,
  daily: data.daily,
  mandatory: data.mandatory,
  // A mandatory action cannot have an unlock threshold (validated by the API as well).
  unlockAfterPoints: data.mandatory ? 0 : Math.max(0, data.unlockAfterPoints ?? 0),
  sortOrder: data.sortOrder,
  targetUrl: data.targetUrl,
  icon: data.icon,
  // Answer actions (feature 008): `null` when the type does not use the field.
  entryLabel: data.entryLabel ?? null,
  entryValue: data.entryValue ?? null,
  instructions: data.instructions ?? null,
  eventStartAt: data.eventStartAt ?? null,
  eventEndAt: data.eventEndAt ?? null,
  // Level 3 (feature 009): `null` when the type does not use the field.
  referralLimit: data.referralLimit ?? null,
  minPreviousCampaigns: data.minPreviousCampaigns ?? null,
  survey: normalizeSurveyForSave(data.survey),
  // Instagram (feature 011): `null` when the type does not use it.
  minMentions: data.minMentions ?? null,
  // Feature 014: brand profile × content link (the API forces true on 2/52).
  useBrandProfile: data.useBrandProfile ?? false,
});

/** CampaignEntry Service — organizer CRUD of a campaign's entry actions ("métodos de pontuar"). */
class CampaignEntryService {
  private config: CampaignEntryServiceConfig;

  constructor(config: CampaignEntryServiceConfig = { onUnauthorized: handleUnauthorized }) {
    this.config = config;
  }

  private async handleResponse<T>(response: Response): Promise<T> {
    if (response.status === 401) {
      this.config.onUnauthorized?.();
      throw new Error('Unauthorized');
    }
    if (!response.ok) {
      throw panelError(await readEntryApiError(response));
    }
    return response.json();
  }

  /** Insert/update return the DTO itself, or a StatusResult (`sucesso: false`) on failure. */
  private toGetResult(body: EntryMethodDto | FailureBody | null): EntryMethodGetResult {
    const failure = body as FailureBody | null;
    if (!body || failure?.sucesso === false || !('entryId' in body)) {
      const erros = failure?.erros ?? null;
      return {
        sucesso: false,
        mensagem: describeFailure(failure?.mensagem, erros) || 'Request failed',
        erros,
        entryMethod: null,
      };
    }
    return { sucesso: true, mensagem: null, erros: null, entryMethod: fromDto(body as EntryMethodDto) };
  }

  private toStatusResult(body: EntryMethodStatusResult | null): EntryMethodStatusResult {
    if (!body) return { sucesso: false, mensagem: 'Request failed', erros: null };
    if (body.sucesso) return body;
    return { ...body, mensagem: describeFailure(body.mensagem, body.erros) || 'Request failed' };
  }

  /**
   * Entry actions of a campaign as the organizer edits them, with the secret code (REST GET
   * /api/CampaignEntry/list/{campaignId}; another owner's campaign → 404 ApiError). The GraphQL
   * schemas never expose `entryValue`, so the builder reads the tasks here.
   */
  async list(campaignId: number): Promise<EntryMethodListResult> {
    const response = await fetch(`${API_BASE}/list/${campaignId}`, { headers: getHeaders(true) });
    const body = await this.handleResponse<EntryMethodDto[] | FailureBody | null>(response);
    if (!Array.isArray(body)) {
      const failure = body as FailureBody | null;
      return {
        sucesso: false,
        mensagem: describeFailure(failure?.mensagem, failure?.erros) || 'Request failed',
        erros: failure?.erros ?? null,
        entryMethods: [],
      };
    }
    return { sucesso: true, mensagem: null, erros: null, entryMethods: body.map(fromDto).sort(bySortOrder) };
  }

  /** Create an entry action (REST POST /api/CampaignEntry/insert). Validation errors throw an ApiError (400). */
  async insert(data: EntryMethodInsertInfo): Promise<EntryMethodGetResult> {
    const response = await fetch(`${API_BASE}/insert`, {
      method: 'POST', headers: getHeaders(true), body: JSON.stringify(toRequestBody(data, 0)),
    });
    return this.toGetResult(await this.handleResponse<EntryMethodDto | FailureBody>(response));
  }

  /** Update an entry action (REST POST /api/CampaignEntry/update; unknown or foreign entry → 404). */
  async update(data: EntryMethodUpdateInfo): Promise<EntryMethodGetResult> {
    const response = await fetch(`${API_BASE}/update`, {
      method: 'POST', headers: getHeaders(true), body: JSON.stringify(toRequestBody(data, data.entryId)),
    });
    return this.toGetResult(await this.handleResponse<EntryMethodDto | FailureBody>(response));
  }

  /** Persist the order of the entry actions (REST POST /api/CampaignEntry/reorder). */
  async reorder(items: EntryMethodReorderItem[]): Promise<EntryMethodStatusResult> {
    const body: EntryMethodReorderItem[] = items.map((item) => ({ entryId: item.entryId, sortOrder: item.sortOrder }));
    const response = await fetch(`${API_BASE}/reorder`, {
      method: 'POST', headers: getHeaders(true), body: JSON.stringify(body),
    });
    return this.toStatusResult(await this.handleResponse<EntryMethodStatusResult | null>(response));
  }

  /** Delete an entry action (REST DELETE /api/CampaignEntry/delete/{id}); completions are kept. */
  async delete(id: number): Promise<EntryMethodStatusResult> {
    const response = await fetch(`${API_BASE}/delete/${id}`, {
      method: 'DELETE', headers: getHeaders(true),
    });
    return this.toStatusResult(await this.handleResponse<EntryMethodStatusResult | null>(response));
  }
}

export const campaignEntryService = new CampaignEntryService();
export default CampaignEntryService;
