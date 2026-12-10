import { useContext } from 'react';
import { AccessTokenContext } from '../Contexts/AccessTokenContext';

/** Custom hook to access the AccessToken context. Throws if used outside AccessTokenProvider. */
export const useAccessToken = () => {
  const context = useContext(AccessTokenContext);
  if (!context) throw new Error('useAccessToken must be used within an AccessTokenProvider');
  return context;
};

export default useAccessToken;
