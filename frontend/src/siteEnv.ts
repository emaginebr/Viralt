// Site/project display names (VITE_WEBSITE_NAME -> <title>, VITE_PROJECT_NAME -> header/footer).
// Used by vite.config.ts so the build never ships the raw "%VITE_WEBSITE_NAME%" placeholder
// when the variables are not provided (e.g. Docker build, where .env* files are ignored).

export const DEFAULT_SITE_NAME = 'Viralt';

export const SITE_NAME_KEYS = ['VITE_WEBSITE_NAME', 'VITE_PROJECT_NAME'] as const;

export type SiteNameKey = (typeof SITE_NAME_KEYS)[number];

export type SiteNames = Record<SiteNameKey, string>;

/** Returns each site name from `env`, falling back to "Viralt" when unset, empty or blank. */
export function resolveSiteNames(env: Record<string, string | undefined>): SiteNames {
  const names = {} as SiteNames;
  for (const key of SITE_NAME_KEYS) {
    const value = env[key]?.trim();
    names[key] = value ? value : DEFAULT_SITE_NAME;
  }
  return names;
}

/**
 * Vite `define` entries for the resolved names. Vite 6 applies `import.meta.env.*` defines both to
 * the app code and to the `%VITE_*%` replacement in index.html.
 */
export function siteNameDefines(env: Record<string, string | undefined>): Record<string, string> {
  const names = resolveSiteNames(env);
  const defines: Record<string, string> = {};
  for (const key of SITE_NAME_KEYS) {
    defines[`import.meta.env.${key}`] = JSON.stringify(names[key]);
  }
  return defines;
}
