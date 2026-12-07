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
 * Status of a completion (`client_entries.status`, feature 009 data-model): moderated actions
 * (5 upload, 16 manual purchase) start "em análise" and earn points only when approved; every other
 * completion (and every older row) is approved.
 */
export const CLIENT_ENTRY_STATUS = {
  APPROVED: 1,
  PENDING: 2,
  REJECTED: 3,
} as const;

/** One survey answer as kept in `client_entries.answer_data` (46): `answer` is a list for `multiple`/`single`. */
export interface EntrySurveyAnswerItem {
  questionId: string;
  /** Question text at the time of the answer */
  question: string;
  answer: string | string[];
}

/**
 * One answer kept by a participant (`GET api/Client/answers/{campaignId}`, feature 008): the
 * question answer (7), the secret code accepted (8), the wallet address (22) or, since feature 009,
 * the survey (46, in `answers`). Plain text: always rendered as a text node, never as HTML.
 */
export interface EntryAnswerInfo {
  clientId: number;
  /** `CampaignEntry.entryId` */
  entryId: number;
  /** `EntryActionType` (7, 8, 22 or 46) */
  entryType: number;
  /** Task label (`CampaignEntry.title`) */
  entryTitle: string;
  /** Answer, code or address; `null` for the survey (46), whose answers are in `answers` */
  value: string | null;
  /** Survey (46) answers (`answer_data`); absent for the other types */
  answers?: EntrySurveyAnswerItem[] | null;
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

/**
 * One file / proof of purchase sent to a moderated task (`GET api/Client/submissions/{campaignId}`,
 * `EntrySubmissionInfo`). The file itself is private: read it with `getSubmissionFile` (Blob).
 */
export interface EntrySubmissionInfo {
  clientEntryId: number;
  clientId: number;
  clientName: string | null;
  clientEmail: string | null;
  /** `CampaignEntry.entryId` (the task may have been removed since) */
  entryId: number | null;
  /** 5 upload or 16 manual purchase */
  entryType: number;
  entryTitle: string | null;
  /** `CLIENT_ENTRY_STATUS`: 1 approved, 2 pending, 3 rejected */
  status: number;
  /** Points credited on approval (absent / 0 while pending) */
  entriesEarned?: number | null;
  orderNumber: string | null;
  /** `image/jpeg`, `image/png`, `image/webp`, `image/gif` or `application/pdf` */
  fileContentType: string | null;
  /** UTC `timestamp without time zone` (no `Z`) */
  submittedAt: string | null;
  reviewedAt: string | null;
  /** Plain text typed by the organizer (up to 300) */
  rejectionReason: string | null;
}

/** Submissions API result */
export interface EntrySubmissionListResult {
  submissions: EntrySubmissionInfo[];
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
