/**
 * Instagram profiles, posts, handles and hashtags (feature 011, research R4). Mirror of the backend
 * `Viralt.Domain/Utils/InstagramUrl.cs`, used only for early feedback in the builder and for the
 * public cards: the API stays the source of truth. No call to Instagram is ever made.
 *
 * - username: 1–30 characters `[a-z0-9._]` (stored in lower case), no dot at the start or at the end
 *   and no `..`; reserved first paths (`p`, `reel`…) are refused;
 * - hosts: `instagram.com`, `www.instagram.com`, `m.instagram.com`;
 * - querystring and fragment are always discarded.
 */

export const INSTAGRAM_USERNAME_MAX_LENGTH = 30;
/** Keyword (54) and hashtags (57) limit (`entry_label`). */
export const INSTAGRAM_LABEL_MAX_LENGTH = 100;
/** Tag friends (55): 1 to 5 friends, default 2 (entry-methods.md §12.2). */
export const INSTAGRAM_MIN_MENTIONS_MIN = 1;
export const INSTAGRAM_MIN_MENTIONS_MAX = 5;
export const INSTAGRAM_MIN_MENTIONS_DEFAULT = 2;

export const INSTAGRAM_BASE_URL = 'https://www.instagram.com/';

const HOSTS: ReadonlySet<string> = new Set(['instagram.com', 'www.instagram.com', 'm.instagram.com']);

/** First path segments that are not profiles. */
const RESERVED: ReadonlySet<string> = new Set(['p', 'reel', 'reels', 'explore', 'stories', 'accounts', 'direct', 'tv']);

const USERNAME_PATTERN = /^[a-z0-9._]{1,30}$/;
const POST_ID_PATTERN = /^[A-Za-z0-9_-]{5,64}$/;
const HASHTAG_PATTERN = /^#[\p{L}\p{N}_]{1,100}$/u;

/** 1–30 characters of `[a-z0-9._]`, no dot at the start or at the end, no `..`, not reserved. */
export const isValidInstagramUsername = (username: string): boolean =>
  !!username
  && username.length <= INSTAGRAM_USERNAME_MAX_LENGTH
  && USERNAME_PATTERN.test(username)
  && !username.startsWith('.')
  && !username.endsWith('.')
  && !username.includes('..')
  && !RESERVED.has(username);

const looksLikeUrl = (value: string): boolean => value.includes('/') || /instagram\.com/i.test(value);

/** Whether the host of an http(s) URL (or a scheme-less address) is an Instagram host. */
const parseUrl = (value: string): URL | null => {
  const candidate = value.includes('://') ? value : `https://${value}`;
  try {
    const url = new URL(candidate);
    if (url.protocol !== 'http:' && url.protocol !== 'https:') return null;
    return url;
  } catch {
    return null;
  }
};

/** http(s) URL on an Instagram host (no user info, default port), or null. */
const parseInstagramUrl = (value: string): URL | null => {
  const url = parseUrl(value);
  if (!url || !HOSTS.has(url.hostname.toLowerCase()) || url.username || url.password || url.port) return null;
  return url;
};

const segmentsOf = (url: URL): string[] => url.pathname.split('/').filter(Boolean).map((part) => {
  try {
    return decodeURIComponent(part);
  } catch {
    return part;
  }
});

/**
 * Participant's or profile's handle (`@ana`, `ana` or a profile link) as the bare lower-case
 * username, without "@" (`ana`). Null for blank, invalid or reserved values.
 */
export const normalizeInstagramHandle = (input: string | null | undefined): string | null => {
  const value = (input ?? '').trim();
  if (!value) return null;
  let candidate: string;
  if (looksLikeUrl(value)) {
    const url = parseInstagramUrl(value);
    if (!url) return null;
    const segments = segmentsOf(url);
    if (segments.length !== 1) return null;
    candidate = segments[0];
  } else {
    candidate = value.startsWith('@') ? value.slice(1) : value;
  }
  candidate = candidate.toLowerCase();
  return isValidInstagramUsername(candidate) ? candidate : null;
};

/** `https://www.instagram.com/{handle}/`. */
export const instagramProfileUrl = (handle: string): string => `${INSTAGRAM_BASE_URL}${handle}/`;

/** Profile (`@marca`, `marca` or a profile link) as `https://www.instagram.com/marca/`, or null. */
export const normalizeInstagramProfile = (input: string | null | undefined): string | null => {
  const handle = normalizeInstagramHandle(input);
  return handle ? instagramProfileUrl(handle) : null;
};

export interface InstagramPost {
  /** `https://www.instagram.com/p/{id}/` or `/reel/{id}/` */
  url: string;
  kind: 'p' | 'reel';
  id: string;
}

/**
 * Post or reel (`instagram.com/p/{id}`, `/reel/{id}` or `/{usuario}/p/{id}`), without querystring.
 * The id keeps its case (Instagram ids are case-sensitive).
 */
export const normalizeInstagramPost = (input: string | null | undefined): InstagramPost | null => {
  const value = (input ?? '').trim();
  if (!value) return null;
  const url = parseInstagramUrl(value);
  if (!url) return null;
  const segments = segmentsOf(url);
  let kind: string;
  let id: string;
  if (segments.length === 2) {
    [kind, id] = segments;
  } else if (segments.length === 3 && isValidInstagramUsername(segments[0].toLowerCase())) {
    [, kind, id] = segments;
  } else {
    return null;
  }
  kind = kind.toLowerCase();
  if ((kind !== 'p' && kind !== 'reel') || !POST_ID_PATTERN.test(id)) return null;
  return { url: `${INSTAGRAM_BASE_URL}${kind}/${id}/`, kind, id };
};

/** `@handle` of a saved profile URL (or of anything `normalizeInstagramHandle` accepts), or null. */
export const instagramHandleLabel = (profile: string | null | undefined): string | null => {
  const handle = normalizeInstagramHandle(profile);
  return handle ? `@${handle}` : null;
};

/** `instagram.com/p/{id}/` (display form of a post URL, without `https://www.`). */
export const instagramDisplayUrl = (url: string): string => url.replace(/^https?:\/\/(www\.)?/i, '');

// ---------------------------------------------------------------------------------------------
// Builder validation (docs/design/entry-methods.md §12.6)
// ---------------------------------------------------------------------------------------------

export type InstagramProfileError = 'igProfileRequired' | 'igProfileInvalid' | 'igProfileIsPost' | 'igProfileOtherSite';
export type InstagramPostError = 'igPostRequired' | 'igPostIsProfile' | 'igPostOtherSite' | 'igPostInvalid';

/** Error of a profile field (empty = required), or null when valid. */
export const instagramProfileError = (input: string | null | undefined): InstagramProfileError | null => {
  const value = (input ?? '').trim();
  if (!value) return 'igProfileRequired';
  if (normalizeInstagramHandle(value)) return null;
  if (looksLikeUrl(value)) {
    if (!parseInstagramUrl(value)) return parseUrl(value) && !value.toLowerCase().includes('instagram.com') ? 'igProfileOtherSite' : 'igProfileInvalid';
    if (normalizeInstagramPost(value)) return 'igProfileIsPost';
  }
  return 'igProfileInvalid';
};

/** Error of a post field (empty = required), or null when valid. */
export const instagramPostError = (input: string | null | undefined): InstagramPostError | null => {
  const value = (input ?? '').trim();
  if (!value) return 'igPostRequired';
  if (normalizeInstagramPost(value)) return null;
  if (!looksLikeUrl(value)) return normalizeInstagramHandle(value) ? 'igPostIsProfile' : 'igPostInvalid';
  if (!parseInstagramUrl(value)) {
    return parseUrl(value) && !value.toLowerCase().includes('instagram.com') ? 'igPostOtherSite' : 'igPostInvalid';
  }
  return normalizeInstagramHandle(value) ? 'igPostIsProfile' : 'igPostInvalid';
};

/** Hashtags separated by single spaces, trimmed (`"  #marca   #promo "` → `"#marca #promo"`); '' when blank. */
export const normalizeHashtags = (input: string | null | undefined): string =>
  (input ?? '').trim().replace(/\s+/g, ' ');

/** Builder blur: adds the missing "#" and joins repeated spaces (`suamarca  promo` → `#suamarca #promo`). */
export const formatHashtagsInput = (input: string | null | undefined): string => {
  const normalized = normalizeHashtags(input);
  if (!normalized) return '';
  return normalized.split(' ').map((tag) => (tag.startsWith('#') ? tag : `#${tag}`)).join(' ');
};

/** First token that is not `#[\p{L}\p{N}_]{1,100}`, or null when every token is valid. */
export const firstInvalidHashtag = (input: string | null | undefined): string | null => {
  const normalized = normalizeHashtags(input);
  if (!normalized) return null;
  return normalized.split(' ').find((tag) => !HASHTAG_PATTERN.test(tag)) ?? null;
};

/** Every token is a valid hashtag and the whole text has up to 100 characters. */
export const areValidHashtags = (input: string | null | undefined): boolean => {
  const normalized = normalizeHashtags(input);
  return !!normalized && normalized.length <= INSTAGRAM_LABEL_MAX_LENGTH && firstInvalidHashtag(normalized) === null;
};
