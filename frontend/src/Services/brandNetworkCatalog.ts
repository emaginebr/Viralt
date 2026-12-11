/**
 * Frontend part of the brand network catalog (docs/design/brands.md §3). Order, names, domains and
 * `contentUrlHasProfile` come from `GET api/Brand/networks`; this file only adds the icon, the
 * `--color-platform-<token>` and the placeholder per `network`, plus the local URL checks.
 */
import {
  faBandcamp,
  faBluesky,
  faDiscord,
  faEbay,
  faEtsy,
  faFacebook,
  faGoodreads,
  faInstagram,
  faLinkedin,
  faMedium,
  faPatreon,
  faPinterest,
  faReddit,
  faSnapchat,
  faSoundcloud,
  faSpotify,
  faSteam,
  faTelegram,
  faThreads,
  faTiktok,
  faTumblr,
  faTwitch,
  faVimeoV,
  faXTwitter,
  faYoutube,
} from '@fortawesome/free-brands-svg-icons';
import { faLink, faNewspaper, faVideo } from '@fortawesome/free-solid-svg-icons';
import type { IconDefinition } from '@fortawesome/fontawesome-svg-core';
import { BRAND_NETWORK_LINK, type BrandNetworkInfo } from '../types/brand';
import { normalizeInstagramProfile } from './instagram';

/** Network id of Instagram (accepts `@usuario`, normalized to the profile URL). */
export const BRAND_NETWORK_INSTAGRAM = 1;

export interface BrandNetworkVisual {
  /** i18n key suffix (`brands.networks.<key>`) and fallback name. */
  key: string;
  icon: IconDefinition;
  /** `--color-platform-<token>`; null = neutral tile (extra link). */
  token: string | null;
  placeholder: string;
}

const VISUALS: Record<number, BrandNetworkVisual> = {
  1: { key: 'instagram', icon: faInstagram, token: 'instagram', placeholder: 'https://www.instagram.com/suamarca/' },
  2: { key: 'facebook', icon: faFacebook, token: 'facebook', placeholder: 'https://www.facebook.com/suamarca' },
  3: { key: 'x', icon: faXTwitter, token: 'x', placeholder: 'https://x.com/suamarca' },
  4: { key: 'tiktok', icon: faTiktok, token: 'tiktok', placeholder: 'https://www.tiktok.com/@suamarca' },
  5: { key: 'youtube', icon: faYoutube, token: 'youtube', placeholder: 'https://www.youtube.com/@suamarca' },
  6: { key: 'linkedin', icon: faLinkedin, token: 'linkedin', placeholder: 'https://www.linkedin.com/company/suamarca' },
  7: { key: 'threads', icon: faThreads, token: 'threads', placeholder: 'https://www.threads.net/@suamarca' },
  8: { key: 'pinterest', icon: faPinterest, token: 'pinterest', placeholder: 'https://www.pinterest.com/suamarca' },
  9: { key: 'twitch', icon: faTwitch, token: 'twitch', placeholder: 'https://www.twitch.tv/suamarca' },
  10: { key: 'telegram', icon: faTelegram, token: 'telegram', placeholder: 'https://t.me/suamarca' },
  11: { key: 'discord', icon: faDiscord, token: 'discord', placeholder: 'https://discord.gg/convite' },
  12: { key: 'spotify', icon: faSpotify, token: 'spotify', placeholder: 'https://open.spotify.com/artist/…' },
  13: { key: 'soundcloud', icon: faSoundcloud, token: 'soundcloud', placeholder: 'https://soundcloud.com/suamarca' },
  14: { key: 'bluesky', icon: faBluesky, token: 'bluesky', placeholder: 'https://bsky.app/profile/suamarca.bsky.social' },
  15: { key: 'kick', icon: faVideo, token: 'kick', placeholder: 'https://kick.com/suamarca' },
  16: { key: 'reddit', icon: faReddit, token: 'reddit', placeholder: 'https://www.reddit.com/r/suamarca' },
  17: { key: 'snapchat', icon: faSnapchat, token: 'snapchat', placeholder: 'https://www.snapchat.com/add/suamarca' },
  18: { key: 'tumblr', icon: faTumblr, token: 'tumblr', placeholder: 'https://suamarca.tumblr.com' },
  19: { key: 'medium', icon: faMedium, token: 'medium', placeholder: 'https://medium.com/@suamarca' },
  20: { key: 'substack', icon: faNewspaper, token: 'substack', placeholder: 'https://suamarca.substack.com' },
  21: { key: 'patreon', icon: faPatreon, token: 'patreon', placeholder: 'https://www.patreon.com/suamarca' },
  22: { key: 'vimeo', icon: faVimeoV, token: 'vimeo', placeholder: 'https://vimeo.com/suamarca' },
  23: { key: 'bandcamp', icon: faBandcamp, token: 'bandcamp', placeholder: 'https://suamarca.bandcamp.com' },
  24: { key: 'steam', icon: faSteam, token: 'steam', placeholder: 'https://store.steampowered.com/app/…' },
  25: { key: 'etsy', icon: faEtsy, token: 'etsy', placeholder: 'https://www.etsy.com/shop/suamarca' },
  26: { key: 'ebay', icon: faEbay, token: 'ebay', placeholder: 'https://www.ebay.com/str/suamarca' },
  27: { key: 'goodreads', icon: faGoodreads, token: 'goodreads', placeholder: 'https://www.goodreads.com/author/show/…' },
  [BRAND_NETWORK_LINK]: { key: 'link', icon: faLink, token: null, placeholder: 'https://apps.apple.com/app/id…' },
};

const FALLBACK: BrandNetworkVisual = { key: 'link', icon: faLink, token: null, placeholder: 'https://' };

/** Icon, color token and placeholder of a network (unknown ids → neutral link). */
export const getBrandNetworkVisual = (network: number): BrandNetworkVisual => VISUALS[network] ?? FALLBACK;

/** Inline CSS vars of a network tile (platform color + ink); null for the neutral tile. */
export const brandNetworkTileStyle = (network: number): { background: string; color: string } | null => {
  const { token } = getBrandNetworkVisual(network);
  return token
    ? { background: `var(--color-platform-${token})`, color: `var(--color-platform-${token}-ink)` }
    : null;
};

/** Host of a URL in lower case, without `www.`/`m.`; null when it is not an http(s) URL. */
export const brandUrlHost = (value: string | null | undefined): string | null => {
  const text = (value ?? '').trim();
  if (!text) return null;
  try {
    const url = new URL(text);
    if (url.protocol !== 'http:' && url.protocol !== 'https:') return null;
    if (!url.hostname) return null;
    return url.hostname.toLowerCase().replace(/^(www|m)\./, '');
  } catch {
    return null;
  }
};

/** True for a complete http(s) URL with a host. */
export const isHttpUrl = (value: string | null | undefined): boolean => brandUrlHost(value) !== null;

/** True when `url` is http(s) and its host is one of `domains` or a subdomain of one. */
export const isUrlOfDomains = (url: string, domains: string[]): boolean => {
  const host = brandUrlHost(url);
  if (!host) return false;
  if (domains.length === 0) return true;
  return domains.some((domain) => {
    const clean = domain.toLowerCase().replace(/^(www|m)\./, '');
    return host === clean || host.endsWith(`.${clean}`);
  });
};

/**
 * Prefixes `https://` when the text looks like a domain without scheme (`pontua.app`,
 * `www.pontua.app/x`); anything else is returned as typed.
 */
export const withHttpsScheme = (value: string): string => {
  const text = value.trim();
  if (!text || /^[a-z][a-z0-9+.-]*:/i.test(text)) return text;
  if (/^[a-z0-9-]+(\.[a-z0-9-]+)+(\/.*)?$/i.test(text)) return `https://${text}`;
  return text;
};

/**
 * Value of a profile when leaving the field: Instagram accepts `@usuario` (→ profile URL), the other
 * networks get `https://` when the scheme is missing.
 */
export const normalizeBrandProfileUrl = (network: number, value: string): string => {
  const text = value.trim();
  if (!text) return text;
  if (network === BRAND_NETWORK_INSTAGRAM) {
    const profile = normalizeInstagramProfile(text);
    if (profile) return profile;
  }
  return withHttpsScheme(text);
};

/**
 * Catalog used while `GET api/Brand/networks` is unavailable: the 27 networks in the design order,
 * without domains (the local domain check is skipped; the server still validates).
 */
export const fallbackNetworkCatalog = (): BrandNetworkInfo[] =>
  Array.from({ length: 27 }, (_, index): BrandNetworkInfo => ({
    network: index + 1,
    name: '',
    domains: [],
    entryTypes: [],
    contentUrlHasProfile: false,
  }));

/** The 27 networks of the catalog (no extra link), in the catalog order. */
export const socialNetworks = (catalog: BrandNetworkInfo[]): BrandNetworkInfo[] =>
  catalog.filter((item) => item.network !== BRAND_NETWORK_LINK);
