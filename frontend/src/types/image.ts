/** Image Types — organizer image upload (`POST api/Image/uploadImageUser`) */

/** Upload response: `{ sucesso, mensagem, erros, value }`, with the public URL in `value` */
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
