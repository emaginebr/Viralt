import type { ReactNode } from 'react';
import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { useAuth } from '../hooks/useAuth';
import { LOGIN_PATH } from '../Services/apiHelpers';

interface RequireAuthProps {
  /** Protected content; without children it renders the nested routes (<Outlet />). */
  children?: ReactNode;
}

/**
 * Route guard of the organizer panel: without a (non-expired) session, redirects to the login
 * with `returnUrl`, so the organizer comes back to the same page after signing in.
 */
const RequireAuth = ({ children }: RequireAuthProps) => {
  const { isAuthenticated } = useAuth();
  const location = useLocation();

  if (!isAuthenticated) {
    const returnUrl = `${location.pathname}${location.search}`;
    return <Navigate to={`${LOGIN_PATH}?returnUrl=${encodeURIComponent(returnUrl)}`} replace />;
  }

  return <>{children ?? <Outlet />}</>;
};

export default RequireAuth;
