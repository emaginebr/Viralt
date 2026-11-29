import type { ImageUploadResult } from '../types/image';
import { getApiUrl, getHeaders, handleUnauthorized, readApiError } from './apiHelpers';

const API_BASE = `${getApiUrl()}/api/Image`;

interface ImageServiceConfig {
  onUnauthorized?: () => void;
}

/** Image Service — organizer image upload (multipart, Bearer) */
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
      throw await readApiError(response);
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
}

export const imageService = new ImageService();
export default ImageService;
