import type {
  ClientInfo, ClientListResult, ClientGetResult, StatusResult, EntryAnswerInfo, EntryAnswerListResult,
  EntrySubmissionInfo, EntrySubmissionListResult,
} from '../types/client';
import { getApiUrl, getHeaders, handleUnauthorized, panelError, readApiError } from './apiHelpers';
import { graphqlQuery, GRAPHQL_ADMIN } from './graphqlClient';

const API_BASE = `${getApiUrl()}/api/Client`;

interface ClientServiceConfig {
  onUnauthorized?: () => void;
}

/**
 * Client fields readable through GraphQL. ClientPublicType is the `Client` type of the single
 * schema and ignores email, phone, ipAddress, userAgent, birthday and token everywhere.
 */
const CLIENT_FIELDS = `
  clientId
  campaignId
  createdAt
  name
  status
  referralToken
  referredByClientId
  countryCode
  totalEntries
  emailVerified
  isWinner
  isDisqualified
`;

/** Fields of ClientInfo that the GraphQL schema hides. */
type HiddenClientField = 'email' | 'phone' | 'ipAddress' | 'userAgent' | 'birthday' | 'token';

/** `Client` as returned by GraphQL. */
interface ClientNode extends Omit<ClientInfo, HiddenClientField> {}

const fromNode = (node: ClientNode): ClientInfo => ({
  ...node,
  email: null,
  phone: null,
  ipAddress: null,
  userAgent: null,
  birthday: null,
  token: null,
});

/** Client Service — Manages all API operations related to clients (participants) */
class ClientService {
  private config: ClientServiceConfig;

  constructor(config: ClientServiceConfig = { onUnauthorized: handleUnauthorized }) {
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

  /**
   * List the participants of a campaign with every field (email included):
   * GET /api/Client/export/{campaignId}?format=json returns the ClientInfo DTO list.
   * (GraphQL `clientsByCampaign` would hide email/phone.)
   */
  async listByCampaign(campaignId: number): Promise<ClientListResult> {
    const response = await fetch(`${API_BASE}/export/${campaignId}?format=json`, { headers: getHeaders(true) });
    const clients = await this.handleResponse<ClientInfo[] | null>(response);
    return { sucesso: true, mensagem: null, erros: null, clients: Array.isArray(clients) ? clients : [] };
  }

  /**
   * Answers kept by the participants of a campaign (REST GET /api/Client/answers/{campaignId}):
   * question (7), secret code (8) and wallet (22) tasks only. Another owner's campaign → 404 (ApiError).
   */
  async getAnswers(campaignId: number): Promise<EntryAnswerListResult> {
    const response = await fetch(`${API_BASE}/answers/${campaignId}`, { headers: getHeaders(true) });
    const body = await this.handleResponse<EntryAnswerInfo[] | null>(response);
    const answers = (Array.isArray(body) ? body : []).map((item): EntryAnswerInfo => ({
      clientId: item.clientId,
      entryId: item.entryId,
      entryType: item.entryType,
      entryTitle: item.entryTitle ?? '',
      // The survey (46) comes with `value: null` and its snapshot in `answers`.
      value: item.value ?? (Array.isArray(item.answers) ? null : ''),
      ...(Array.isArray(item.answers) ? { answers: item.answers } : {}),
      completedAt: item.completedAt ?? null,
    }));
    return { sucesso: true, mensagem: null, erros: null, answers };
  }

  /**
   * Files and proofs of purchase sent to the moderated tasks (REST GET
   * /api/Client/submissions/{campaignId}[?status=]). Without `status`, every submission (the page
   * filters in memory so the counters of every filter are known). Another owner → 404 (ApiError).
   */
  async listSubmissions(campaignId: number, status?: number): Promise<EntrySubmissionListResult> {
    const query = typeof status === 'number' ? `?status=${status}` : '';
    const response = await fetch(`${API_BASE}/submissions/${campaignId}${query}`, { headers: getHeaders(true) });
    const body = await this.handleResponse<EntrySubmissionInfo[] | null>(response);
    return { sucesso: true, mensagem: null, erros: null, submissions: Array.isArray(body) ? body : [] };
  }

  /**
   * The private file of a submission (REST GET /api/Client/submission-file/{clientEntryId}), as a
   * Blob: the caller shows it through `URL.createObjectURL` and revokes it when done. The file never
   * gets a public address.
   */
  async getSubmissionFile(clientEntryId: number): Promise<Blob> {
    const response = await fetch(`${API_BASE}/submission-file/${clientEntryId}`, { headers: getHeaders(true, false) });
    if (response.status === 401) {
      this.config.onUnauthorized?.();
      throw new Error('Unauthorized');
    }
    if (!response.ok) throw panelError(await readApiError(response));
    return response.blob();
  }

  /**
   * Approve a pending submission (REST POST /api/Client/submissions/{id}/approve): credits the
   * current points of the task. 409 → ApiError with `code` `SUBMISSION_ALREADY_REVIEWED` or
   * `SUBMISSION_ENTRY_DELETED`.
   */
  async approveSubmission(clientEntryId: number): Promise<StatusResult> {
    const response = await fetch(`${API_BASE}/submissions/${clientEntryId}/approve`, {
      method: 'POST', headers: getHeaders(true),
    });
    return this.handleResponse<StatusResult>(response);
  }

  /** Reject a pending submission with an optional reason (≤ 300, `null` when empty); 409 as in approve. */
  async rejectSubmission(clientEntryId: number, reason: string | null): Promise<StatusResult> {
    const trimmed = (reason ?? '').trim();
    const response = await fetch(`${API_BASE}/submissions/${clientEntryId}/reject`, {
      method: 'POST', headers: getHeaders(true), body: JSON.stringify({ reason: trimmed ? trimmed : null }),
    });
    return this.handleResponse<StatusResult>(response);
  }

  /**
   * Newsletter subscribers of a campaign (REST GET /api/Client/newsletter/{campaignId}) as CSV
   * (UTF-8 with BOM, built by the server). Returns the Blob and the file name to save.
   */
  async exportNewsletter(campaignId: number): Promise<{ blob: Blob; fileName: string }> {
    const response = await fetch(`${API_BASE}/newsletter/${campaignId}`, { headers: getHeaders(true, false) });
    if (response.status === 401) {
      this.config.onUnauthorized?.();
      throw new Error('Unauthorized');
    }
    if (!response.ok) throw panelError(await readApiError(response));
    return { blob: await response.blob(), fileName: `newsletter-${campaignId}.csv` };
  }

  /** Get a client by ID (GraphQL `clientById` is a list: first item or null; email/phone hidden) */
  async getById(id: number): Promise<ClientGetResult> {
    const query = `
      query GetClientById($id: Long!) {
        clientById(id: $id) {
          ${CLIENT_FIELDS}
        }
      }
    `;
    const data = await graphqlQuery<{ clientById: ClientNode[] | null }>(GRAPHQL_ADMIN, query, { id }, true);
    const node = data?.clientById?.[0];
    return { sucesso: true, mensagem: null, erros: null, client: node ? fromNode(node) : null };
  }

  /** Disqualify a participant (REST POST /api/Client/disqualify/{id}; 404 + StatusResult when not found) */
  async disqualify(id: number): Promise<StatusResult> {
    const response = await fetch(`${API_BASE}/disqualify/${id}`, {
      method: 'POST', headers: getHeaders(true),
    });
    if (response.status === 404) {
      return response.json() as Promise<StatusResult>;
    }
    return this.handleResponse<StatusResult>(response);
  }

  /** Delete a client by ID (REST DELETE /api/Client/delete/{id}) */
  async delete(id: number): Promise<StatusResult> {
    const response = await fetch(`${API_BASE}/delete/${id}`, {
      method: 'DELETE', headers: getHeaders(true),
    });
    return this.handleResponse<StatusResult>(response);
  }
}

export const clientService = new ClientService();
export default ClientService;
