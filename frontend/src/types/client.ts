/** Client Types — Types for the client/participant system */

/** Main client information */
export interface ClientInfo {
  clientId: number;
  campaignId: number;
  createdAt: string;
  token: string;
  name: string;
  email: string;
  phone: string;
  birthday: string | null;
  status: number | null;
  referralToken: string | null;
  referredByClientId: number | null;
  ipAddress: string | null;
  countryCode: string | null;
  userAgent: string | null;
  totalEntries: number;
  emailVerified: boolean;
  isWinner: boolean;
  isDisqualified: boolean;
}

/** Data required to create a new client (no ID) */
export interface ClientInsertInfo {
  campaignId: number;
  name: string;
  email: string;
  phone: string;
  birthday: string | null;
  referredByClientId: number | null;
  ipAddress: string | null;
  countryCode: string | null;
  userAgent: string | null;
}

/** Data required to update an existing client (includes ID) */
export interface ClientUpdateInfo extends ClientInsertInfo {
  clientId: number;
  emailVerified: boolean;
  isWinner: boolean;
  isDisqualified: boolean;
}

/** Client list API result */
export interface ClientListResult {
  clients: ClientInfo[];
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
}

/** Client get API result */
export interface ClientGetResult {
  client: ClientInfo | null;
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
}

/**
 * One answer kept by a participant (`GET api/Client/answers/{campaignId}`, feature 008): the
 * question answer (7), the secret code accepted (8) or the wallet address (22). Plain text: always
 * rendered as a text node, never as HTML.
 */
export interface EntryAnswerInfo {
  clientId: number;
  /** `CampaignEntry.entryId` */
  entryId: number;
  /** `EntryActionType` (7, 8 or 22) */
  entryType: number;
  /** Task label (`CampaignEntry.title`) */
  entryTitle: string;
  value: string;
  /** UTC `timestamp without time zone` (no `Z`) */
  completedAt: string | null;
}

/** Answers API result */
export interface EntryAnswerListResult {
  answers: EntryAnswerInfo[];
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
}

/** Status-only result */
export interface StatusResult {
  sucesso: boolean;
  mensagem: string;
  erros: string[] | null;
}
