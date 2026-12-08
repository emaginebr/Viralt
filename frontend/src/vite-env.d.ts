/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_API_URL?: string;
  readonly VITE_SITE_BASENAME?: string;
  readonly VITE_PROJECT_NAME?: string;
  readonly VITE_WEBSITE_NAME?: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
