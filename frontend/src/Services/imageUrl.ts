/**
 * Display helpers for stored image values (feature 007). A campaign/prize image is stored as a
 * relative platform key (`campaigns/{userId}/{guid}.ext`) or, for old data, as a full `http(s)`
 * link. Only the resolved URL (`logoImageUrl`, `topImageUrl`, `bgImageUrl`, `imageUrl`) can be used
 * as `src`; a legacy link is already a URL, so it is accepted as a fallback.
 */

/** True for a legacy image link saved before the upload (`http://` or `https://`). */
export const isLegacyImageLink = (value: string | null | undefined): boolean =>
  !!value && /^https?:\/\//i.test(value.trim());

/**
 * Address to display: the resolved URL when present, else the raw value only if it is a legacy
 * link (a bare key is never a valid `src`). `null` = no image.
 */
export const resolveImageSrc = (
  url: string | null | undefined,
  raw: string | null | undefined,
): string | null => {
  if (url && url.trim()) return url;
  if (raw && isLegacyImageLink(raw)) return raw.trim();
  return null;
};
