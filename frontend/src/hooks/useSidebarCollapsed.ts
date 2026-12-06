import { useCallback, useEffect, useState } from 'react';

/** localStorage key of the organizer sidebar state (`"true"` = collapsed). */
export const SIDEBAR_COLLAPSED_STORAGE_KEY = 'viralt:sidebar-collapsed';

/** id of the lg+ panel sidebar (Header.tsx), referenced by the toggle button's aria-controls. */
export const PANEL_SIDEBAR_ID = 'panel-sidebar';

/** Reads the persisted state; any failure (no storage, private mode, quota) means expanded. */
export const readSidebarCollapsed = (): boolean => {
  try {
    return window.localStorage.getItem(SIDEBAR_COLLAPSED_STORAGE_KEY) === 'true';
  } catch {
    return false;
  }
};

const writeSidebarCollapsed = (collapsed: boolean): void => {
  try {
    window.localStorage.setItem(SIDEBAR_COLLAPSED_STORAGE_KEY, String(collapsed));
  } catch {
    // Storage unavailable: the state still works for the current session.
  }
};

export interface SidebarCollapsedState {
  /** `true` = the lg+ sidebar shows only the brand mark and the icons. */
  collapsed: boolean;
  toggle: () => void;
  setCollapsed: (collapsed: boolean) => void;
}

/**
 * Collapsed state of the organizer sidebar (lg+ only), persisted in localStorage.
 * Owned by the Layout, which passes it to the Header (sidebar width) and uses it for its own
 * left padding, so both always agree. Default: expanded.
 */
export const useSidebarCollapsed = (): SidebarCollapsedState => {
  const [collapsed, setCollapsedState] = useState<boolean>(readSidebarCollapsed);

  useEffect(() => {
    writeSidebarCollapsed(collapsed);
  }, [collapsed]);

  const toggle = useCallback(() => setCollapsedState((current) => !current), []);
  const setCollapsed = useCallback((value: boolean) => setCollapsedState(value), []);

  return { collapsed, toggle, setCollapsed };
};

export default useSidebarCollapsed;
