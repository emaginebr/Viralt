import { useContext } from 'react';
import { CampaignEntryContext } from '../Contexts/CampaignEntryContext';

/** Custom hook to access the CampaignEntry context. Throws if used outside CampaignEntryProvider. */
export const useCampaignEntry = () => {
  const context = useContext(CampaignEntryContext);
  if (!context) throw new Error('useCampaignEntry must be used within a CampaignEntryProvider');
  return context;
};

export default useCampaignEntry;
