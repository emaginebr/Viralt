/** Image Types — organizer image upload (`POST api/Image/uploadImageUser`, `POST api/Image/campaign`) */

/** Avatar upload response: `{ sucesso, mensagem, erros, value }`, with the public URL in `value` */
export interface ImageUploadResult {
  /** Public URL of the uploaded image (S3, prefix `viralt/`) */
  value: string | null;
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
}

/** Result of ImageContext.uploadImageUser */
export interface ImageUploadActionResult {
  sucesso: boolean;
  /** Public URL when `sucesso` */
  url: string | null;
  mensagem: string | null;
}

/**
 * Raw body of `POST api/Image/campaign` (contracts/image-api.md): `{ sucesso: true, key, url }` or
 * `{ sucesso: false, mensagem }` (400/502).
 */
export interface CampaignImageUploadResponse {
  sucesso: boolean;
  key?: string | null;
  url?: string | null;
  mensagem?: string | null;
  erros?: string[] | null;
}

/**
 * Campaign image just uploaded. `key` (`campaigns/{userId}/{guid}.{ext}`) is what the campaign or
 * prize stores; `url` is only for display.
 */
export interface CampaignImageUpload {
  key: string;
  url: string;
}

/**
 * Image value of a builder field (logo, cover, background, prize). `key` is the stored value: a
 * platform key or a legacy `http(s)` link kept unchanged. `url` is the resolved address to display
 * (`*Url` of the API, or the upload result); `null` when it could not be resolved.
 */
export interface ImageValue {
  key: string;
  url: string | null;
}

/** Options of `uploadCampaignImage`. */
export interface ImageUploadOptions {
  /** Upload progress, 0–100. Only called when the browser knows the total size. */
  onProgress?: (percent: number) => void;
  /** Aborts the request (the promise rejects with `ImageUploadError` code `aborted`). */
  signal?: AbortSignal;
  /**
   * Feature 016: brand of the image (form field `brandId`). With write access on a team brand the
   * API stores it in the brand owner's folder; missing = the user's own folder.
   */
  brandId?: number | null;
}

/**
 * Why an upload failed. `type`, `size` and `multiple` are refused in the browser before sending;
 * `server` carries the API `mensagem`; `unauthorized` already triggered the expired-session flow.
 */
export type ImageUploadErrorCode = 'type' | 'size' | 'multiple' | 'network' | 'server' | 'unauthorized' | 'aborted';
