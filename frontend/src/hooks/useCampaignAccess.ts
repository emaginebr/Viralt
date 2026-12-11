import { useCallback, useContext, useEffect, useState } from 'react';
import CampaignContext from '../Contexts/CampaignContext';
import { ACCESS_DENIED_EVENT } from '../Services/apiHelpers';
import { accessOf, toAccessInfo, type AccessInfo, type OwnerInfo } from '../types/access';

export interface CampaignAccessState {
  /** Access of the user on the campaign; null while loading. */
  access: AccessInfo | null;
  /** Owner of the campaign (team), null when the API did not send it. */
  owner: OwnerInfo | null;
  /** Reads the access again (e.g. after a 403 `ACCESS_WRITE_REQUIRED`). */
  reload: () => Promise<void>;
}

/** Full owner access: data saved before feature 016 only belonged to the signed-in user. */
const OWNER_ACCESS: AccessInfo = toAccessInfo(null);

/**
 * Feature 016: access of the user on a campaign (`GET api/Campaign/get/{id}` → `access`/`owner`),
 * for the pages that hide write / personal-data actions (participants, winners, moderation).
 * A failed read keeps the owner access (the API still refuses what is not allowed); outside a
 * CampaignProvider (isolated tests) the access is the owner's. A 403 `ACCESS_*` of any panel call
 * reloads it, so the page hides what the user can no longer do.
 */
export const useCampaignAccess = (campaignId: number): CampaignAccessState => {
  const context = useContext(CampaignContext);
  const getCampaignFull = context?.getCampaignFull;
  const [access, setAccess] = useState<AccessInfo | null>(getCampaignFull ? null : OWNER_ACCESS);
  const [owner, setOwner] = useState<OwnerInfo | null>(null);

  const reload = useCallback(async (): Promise<void> => {
    if (!getCampaignFull || !Number.isFinite(campaignId) || campaignId <= 0) {
      setAccess(OWNER_ACCESS);
      return;
    }
    try {
      const result = await getCampaignFull(campaignId);
      setAccess(result.campaign ? accessOf(result.campaign) : OWNER_ACCESS);
      setOwner(result.campaign?.owner ?? null);
    } catch {
      setAccess(OWNER_ACCESS);
    }
  }, [campaignId, getCampaignFull]);

  useEffect(() => { void reload(); }, [reload]);

  useEffect(() => {
    const onDenied = () => { void reload(); };
    window.addEventListener(ACCESS_DENIED_EVENT, onDenied);
    return () => window.removeEventListener(ACCESS_DENIED_EVENT, onDenied);
  }, [reload]);

  return { access, owner, reload };
};

export default useCampaignAccess;
