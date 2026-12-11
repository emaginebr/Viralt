import { useAuth } from './useAuth';

/**
 * Signed-in user id, or null — also outside an AuthProvider (shared components rendered by pages
 * that do not need a session). `useAuth` always calls `useContext`, so the hook order is stable.
 */
export const useCurrentUserId = (): number | null => {
  try {
    return useAuth().user?.userId ?? null;
  } catch {
    return null;
  }
};

export default useCurrentUserId;
