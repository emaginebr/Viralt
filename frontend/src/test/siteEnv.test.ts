// Default site names: the build must never ship the raw %VITE_WEBSITE_NAME% placeholder.
import { DEFAULT_SITE_NAME, resolveSiteNames, siteNameDefines } from '../siteEnv';

describe('resolveSiteNames', () => {
  it('defaults both names to Viralt when the variables are missing', () => {
    expect(resolveSiteNames({})).toEqual({
      VITE_WEBSITE_NAME: DEFAULT_SITE_NAME,
      VITE_PROJECT_NAME: DEFAULT_SITE_NAME,
    });
    expect(DEFAULT_SITE_NAME).toBe('Viralt');
  });

  it('defaults empty or blank values to Viralt', () => {
    expect(resolveSiteNames({ VITE_WEBSITE_NAME: '', VITE_PROJECT_NAME: '   ' })).toEqual({
      VITE_WEBSITE_NAME: 'Viralt',
      VITE_PROJECT_NAME: 'Viralt',
    });
  });

  it('keeps provided values (trimmed)', () => {
    expect(resolveSiteNames({ VITE_WEBSITE_NAME: ' Meu Site ', VITE_PROJECT_NAME: 'Projeto' })).toEqual({
      VITE_WEBSITE_NAME: 'Meu Site',
      VITE_PROJECT_NAME: 'Projeto',
    });
  });
});

describe('siteNameDefines', () => {
  it('emits JSON-encoded import.meta.env defines for Vite', () => {
    expect(siteNameDefines({ VITE_PROJECT_NAME: 'Projeto' })).toEqual({
      'import.meta.env.VITE_WEBSITE_NAME': '"Viralt"',
      'import.meta.env.VITE_PROJECT_NAME': '"Projeto"',
    });
  });
});
