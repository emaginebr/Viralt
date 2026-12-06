/** Prize Types — Types for the prize system */

/** Main prize information */
export interface PrizeInfo {
  prizeId: number;
  campaignId: number;
  title: string;
  description: string | null;
  /** Stored value: platform key or legacy link (never use it as `src`; see `imageUrl`). */
  image: string | null;
  quantity: number;
  prizeType: number;
  couponCode: string | null;
  sortOrder: number;
  minEntriesRequired: number | null;
  /** Read-only (feature 007): public URL resolved by the API from `image`; `null` when empty. */
  imageUrl?: string | null;
}

/** Data required to create a new prize (no ID) */
export interface PrizeInsertInfo {
  campaignId: number;
  title: string;
  description: string | null;
  /** Platform key, unchanged legacy link or '' (a new link is refused by the API). */
  image: string | null;
  quantity: number;
  prizeType: number;
  couponCode: string | null;
  sortOrder: number;
  minEntriesRequired: number | null;
}

/** Data required to update an existing prize (includes ID) */
export interface PrizeUpdateInfo extends PrizeInsertInfo {
  prizeId: number;
}

/** Prize list API result */
export interface PrizeListResult {
  sucesso: boolean;
  mensagem: string;
  erros: string[] | null;
  prizes: PrizeInfo[];
}

/** Prize get API result */
export interface PrizeGetResult {
  sucesso: boolean;
  mensagem: string;
  erros: string[] | null;
  prize: PrizeInfo;
}

/** Status-only result */
export interface PrizeStatusResult {
  sucesso: boolean;
  mensagem: string;
  erros: string[] | null;
}
