import { useContext } from 'react';
import { TeamContext } from '../Contexts/TeamContext';

/** Custom hook to access the Team context. Throws if used outside TeamProvider. */
export const useTeam = () => {
  const context = useContext(TeamContext);
  if (!context) throw new Error('useTeam must be used within a TeamProvider');
  return context;
};

export default useTeam;
