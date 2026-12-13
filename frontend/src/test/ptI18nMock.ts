// Shared react-i18next mock with the real pt texts (nested keys, `_one/_other` plurals and
// {{x}} interpolation). Use as `vi.mock('react-i18next', () => import('./ptI18nMock'))`.
import { createElement, Fragment, type ReactNode } from 'react';
import translations from '../../public/locales/pt/translation.json';

const lookup = (key: string): string | undefined => {
  const value = key.split('.').reduce<unknown>(
    (node, part) => (node && typeof node === 'object' ? (node as Record<string, unknown>)[part] : undefined),
    translations as Record<string, unknown>,
  );
  return typeof value === 'string' ? value : undefined;
};

export const t = (key: string, options?: Record<string, unknown>): string => {
  let template: string | undefined;
  if (options && typeof options.count === 'number') {
    template = lookup(`${key}_${options.count === 1 ? 'one' : 'other'}`);
  }
  template = template ?? lookup(key) ?? (typeof options?.defaultValue === 'string' ? options.defaultValue : key);
  return template.replace(/\{\{(\w+)\}\}/g, (match: string, name: string) =>
    (options && name in options ? String(options[name]) : match));
};

const i18n = { language: 'pt', resolvedLanguage: 'pt', changeLanguage: (): Promise<void> => Promise.resolve() };

export const useTranslation = () => ({ t, i18n, ready: true });

export const Trans = ({ i18nKey }: { i18nKey: string; components?: Record<string, ReactNode> }) =>
  createElement(Fragment, null, t(i18nKey));

export const initReactI18next = { type: '3rdParty', init: (): void => undefined };
