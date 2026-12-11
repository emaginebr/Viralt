import { useEffect, type ReactNode } from 'react';
import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { useAuth } from '../hooks/useAuth';
import { LOGIN_PATH } from '../Services/apiHelpers';

/** Feature 016: page of an account whose e-mail is not confirmed (`/account/confirm-email` without code). */
export const CONFIRM_EMAIL_PATH = '/account/confirm-email';

/** Panel routes an unconfirmed account can still open (fix the e-mail). */
const UNCONFIRMED_ALLOWED = ['/account/edit-account', CONFIRM_EMAIL_PATH];

/** True when `pathname` stays open while the account e-mail is not confirmed. */
export const isAllowedWhileUnconfirmed = (pathname: string): boolean =>
  UNCONFIRMED_ALLOWED.some((path) => pathname === path || pathname === `${path}/`);

interface RequireAuthProps {
  /** Protected content; without children it renders the nested routes (<Outlet />). */
  children?: ReactNode;
}

/**
 * Route guard of the organizer panel: without a (non-expired) session, redirects to the login
 * with `returnUrl`, so the organizer comes back to the same page after signing in. With a session
 * whose e-mail is not confirmed (feature 016, FR-014), every panel route except the profile goes to
 * `/account/confirm-email?returnUrl=`. A session saved before feature 010 (no `emailConfirmed`)
 * asks `GET /me` once.
 */
const RequireAuth = ({ children }: RequireAuthProps) => {
  const { isAuthenticated, emailConfirmed, user, loadProfile } = useAuth();
  const location = useLocation();
  const userId = user?.userId ?? null;
  const unknown = isAuthenticated && !!user && user.emailConfirmed === undefined;

  useEffect(() => {
    if (unknown) void loadProfile();
    // Once per signed-in user: loadProfile is stable.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [unknown, userId]);

  const returnUrl = `${location.pathname}${location.search}`;

  if (!isAuthenticated) {
    return <Navigate to={`${LOGIN_PATH}?returnUrl=${encodeURIComponent(returnUrl)}`} replace />;
  }

  if (!emailConfirmed && !isAllowedWhileUnconfirmed(location.pathname)) {
    return <Navigate to={`${CONFIRM_EMAIL_PATH}?returnUrl=${encodeURIComponent(returnUrl)}`} replace />;
  }

  return <>{children ?? <Outlet />}</>;
};

export default RequireAuth;
