import type {
  CampaignImageUpload, CampaignImageUploadResponse, ImageUploadErrorCode, ImageUploadOptions, ImageUploadResult,
} from '../types/image';
import { getApiUrl, getHeaders, handleUnauthorized, panelError, readApiError } from './apiHelpers';

const API_BASE = `${getApiUrl()}/api/Image`;

/** Largest accepted image (same limit as the API: 5 MB). */
export const MAX_IMAGE_BYTES = 5 * 1024 * 1024;

/** Accepted image types (JPG, PNG, GIF, WEBP). SVG and anything else are refused. */
export const ACCEPTED_IMAGE_TYPES = ['image/jpeg', 'image/png', 'image/gif', 'image/webp'] as const;

/** `accept` attribute of the file inputs. */
export const IMAGE_ACCEPT = ACCEPTED_IMAGE_TYPES.join(',');

/** Extensions accepted when the browser gives no MIME type (some drag sources). */
const ACCEPTED_EXTENSIONS = /\.(jpe?g|png|gif|webp)$/i;

/**
 * Upload failure with a code the UI translates (`imageUpload.error*`). `message` is the API
 * `mensagem` for `server` errors; `size` is the file size in bytes for `size` errors.
 */
export class ImageUploadError extends Error {
  readonly code: ImageUploadErrorCode;
  readonly status: number;
  readonly size: number | null;

  constructor(code: ImageUploadErrorCode, message: string = '', status: number = 0, size: number | null = null) {
    super(message);
    this.name = 'ImageUploadError';
    this.code = code;
    this.status = status;
    this.size = size;
  }
}

/**
 * Client-side check before sending (the server stays the source of truth): type JPG/PNG/GIF/WEBP
 * and at most 5 MB. Returns the error, or `null` when the file can be sent.
 */
export const validateImageFile = (file: File): ImageUploadError | null => {
  const type = (file.type || '').toLowerCase();
  const typeOk = type
    ? (ACCEPTED_IMAGE_TYPES as readonly string[]).includes(type)
    : ACCEPTED_EXTENSIONS.test(file.name || '');
  if (!typeOk) return new ImageUploadError('type');
  if (file.size > MAX_IMAGE_BYTES) return new ImageUploadError('size', '', 0, file.size);
  return null;
};

/** Reads `mensagem` (or `erros`) of a JSON error body; empty when there is none. */
const readMessage = (text: string): string => {
  if (!text) return '';
  try {
    const body = JSON.parse(text) as CampaignImageUploadResponse;
    if (body && typeof body === 'object') {
      if (body.mensagem) return body.mensagem;
      if (Array.isArray(body.erros) && body.erros.length > 0) return body.erros.join(' ');
    }
  } catch {
    /* not JSON */
  }
  return '';
};

interface ImageServiceConfig {
  onUnauthorized?: () => void;
}

/** Image Service — organizer image uploads (multipart, Bearer) */
class ImageService {
  private config: ImageServiceConfig;

  constructor(config: ImageServiceConfig = { onUnauthorized: handleUnauthorized }) {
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
    return response.json() as Promise<T>;
  }

  /**
   * Upload an image of the signed-in organizer (field `file`, max 5 MB, JPG/PNG/GIF/WEBP).
   * Content-Type is left to the browser so the multipart boundary is set.
   */
  async uploadImageUser(file: Blob, fileName: string = 'cropped.jpg'): Promise<ImageUploadResult> {
    const formData = new FormData();
    formData.append('file', file, fileName);
    const response = await fetch(`${API_BASE}/uploadImageUser`, {
      method: 'POST', headers: getHeaders(true, false), body: formData,
    });
    return this.handleResponse<ImageUploadResult>(response);
  }

  /**
   * Upload a campaign image (logo, cover, background or prize) to `POST api/Image/campaign`
   * (contracts/frontend-ui.md). Uses XMLHttpRequest for the upload progress. Resolves with
   * `{ key, url }`: the campaign stores only `key`. Rejects with `ImageUploadError`:
   * `type`/`size` (refused before sending), `aborted` (signal), `unauthorized` (401, the
   * expired-session flow runs), `server` (API `mensagem`) or `network`.
   */
  uploadCampaignImage(file: File, options: ImageUploadOptions = {}): Promise<CampaignImageUpload> {
    const { onProgress, signal, brandId } = options;
    const invalid = validateImageFile(file);
    if (invalid) return Promise.reject(invalid);
    if (signal?.aborted) return Promise.reject(new ImageUploadError('aborted'));

    return new Promise<CampaignImageUpload>((resolve, reject) => {
      const xhr = new XMLHttpRequest();
      const onAbortSignal = () => xhr.abort();
      const cleanup = () => signal?.removeEventListener('abort', onAbortSignal);

      xhr.open('POST', `${API_BASE}/campaign`);
      // Bearer only: the browser sets the multipart Content-Type with its boundary.
      for (const [name, value] of Object.entries(getHeaders(true, false))) {
        xhr.setRequestHeader(name, value);
      }

      xhr.upload.onprogress = (event: ProgressEvent) => {
        if (!event.lengthComputable || event.total <= 0) return;
        onProgress?.(Math.min(100, Math.max(0, Math.round((event.loaded / event.total) * 100))));
      };

      xhr.onload = () => {
        cleanup();
        const text = typeof xhr.responseText === 'string' ? xhr.responseText : '';
        if (xhr.status === 401) {
          this.config.onUnauthorized?.();
          reject(new ImageUploadError('unauthorized', '', 401));
          return;
        }
        if (xhr.status < 200 || xhr.status >= 300) {
          reject(new ImageUploadError('server', readMessage(text), xhr.status));
          return;
        }
        let body: CampaignImageUploadResponse | null = null;
        try {
          body = JSON.parse(text) as CampaignImageUploadResponse;
        } catch {
          body = null;
        }
        if (body && body.sucesso && body.key) {
          resolve({ key: body.key, url: body.url ?? '' });
          return;
        }
        reject(new ImageUploadError('server', body?.mensagem ?? '', xhr.status));
      };
      xhr.onerror = () => {
        cleanup();
        reject(new ImageUploadError('network'));
      };
      xhr.ontimeout = () => {
        cleanup();
        reject(new ImageUploadError('network'));
      };
      xhr.onabort = () => {
        cleanup();
        reject(new ImageUploadError('aborted'));
      };

      signal?.addEventListener('abort', onAbortSignal, { once: true });

      const formData = new FormData();
      formData.append('file', file, file.name);
      // Feature 016: the brand decides the owner folder (write access on the brand required).
      if (typeof brandId === 'number' && Number.isInteger(brandId) && brandId > 0) {
        formData.append('brandId', String(brandId));
      }
      xhr.send(formData);
    });
  }
}

export const imageService = new ImageService();

/** `imageService.uploadCampaignImage` as a plain function (default upload of `ImageUpload`). */
export const uploadCampaignImage = (file: File, options?: ImageUploadOptions): Promise<CampaignImageUpload> =>
  imageService.uploadCampaignImage(file, options);

export default ImageService;
