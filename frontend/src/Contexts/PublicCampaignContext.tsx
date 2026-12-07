import { createContext, useState, useCallback, PropsWithChildren } from 'react';
import { publicService, toLocalClientEntry } from '../Services/publicService';
import { isEntryShownToParticipant } from '../Services/entryMethodState';
import { loadParticipantReferralCode, loadParticipantToken, saveParticipantToken } from '../Services/apiHelpers';
import type { CampaignInfo } from '../types/campaign';
import type { EntryCompletionExtra, EntryMethodData, EntrySubmissionInput } from '../types/campaignEntry';
import type { PrizeInfo } from '../types/prize';
import type {
  LeaderboardEntry, ClientEntry, RegisterData, CompleteEntryData,
  RegisterResult, CompleteEntryResult, SubmitEntryResult,
} from '../Services/publicService';

interface PublicCampaignContextType {
  // State
  campaign: CampaignInfo | null;
  /** Campaign prizes, sorted by sortOrder */
  prizes: PrizeInfo[];
  /** Campaign entry actions, sorted by sortOrder */
  entryMethods: EntryMethodData[];
  entries: ClientEntry[];
  leaderboard: LeaderboardEntry[];
  /** Secret participant token (localStorage only; never in a link) */
  myToken: string | null;
  /** Public referral code: the value of `?ref=` in the share link */
  myReferralCode: string | null;
  myEntries: ClientEntry[];
  totalEntries: number;
  loading: boolean;
  error: string | null;
  // Methods
  loadCampaign: (slug: string) => Promise<void>;
  register: (data: RegisterData) => Promise<RegisterResult>;
  /**
   * entryMethodId = CampaignEntry.entryId; `value` = the participant's answer (question, secret
   * code, wallet) as typed, or null. Refusals (`WRONG_CODE`, `TOO_MANY_ATTEMPTS`…) come in the result.
   */
  completeEntry: (entryMethodId: number, value: string | null, extra?: EntryCompletionExtra) => Promise<CompleteEntryResult>;
  /**
   * Upload (5) / manual purchase (16): sends the file (multipart). Success adds a local row "em
   * análise" (status 2, 0 points); refusals come in the result, 429 throws an ApiError.
   */
  submitEntry: (entryMethodId: number, submission: EntrySubmissionInput) => Promise<SubmitEntryResult>;
  loadLeaderboard: (slug: string, top?: number) => Promise<void>;
  loadMyEntries: (token: string) => Promise<void>;
  clearError: () => void;
}

const PublicCampaignContext = createContext<PublicCampaignContextType | undefined>(undefined);

export const PublicCampaignProvider = ({ children }: PropsWithChildren) => {
  const [campaign, setCampaign] = useState<CampaignInfo | null>(null);
  const [prizes, setPrizes] = useState<PrizeInfo[]>([]);
  const [entryMethods, setEntryMethods] = useState<EntryMethodData[]>([]);
  const [entries, setEntries] = useState<ClientEntry[]>([]);
  const [leaderboard, setLeaderboard] = useState<LeaderboardEntry[]>([]);
  const [myToken, setMyToken] = useState<string | null>(null);
  const [myReferralCode, setMyReferralCode] = useState<string | null>(null);
  const [myEntries, setMyEntries] = useState<ClientEntry[]>([]);
  const [totalEntries, setTotalEntries] = useState<number>(0);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleError = (err: unknown): never => {
    const errorMsg = err instanceof Error ? err.message : 'Unknown error';
    setError(errorMsg);
    throw err;
  };

  const loadCampaign = useCallback(async (slug: string): Promise<void> => {
    try {
      setLoading(true);
      setError(null);
      const result = await publicService.getCampaignDetails(slug);
      setCampaign(result ? result.campaign : null);
      setPrizes(result ? result.prizes : []);
      // A link task without URL (legacy seed) is refused by the server: not offered (research R9).
      setEntryMethods(result ? result.entryMethods.filter(isEntryShownToParticipant) : []);
      // Returning participant: reuse the token saved at registration
      setMyToken(result ? loadParticipantToken(slug) : null);
      setMyReferralCode(result ? loadParticipantReferralCode(slug) : null);
    } catch (err) {
      handleError(err);
    } finally {
      setLoading(false);
    }
  }, []);

  const register = useCallback(async (data: RegisterData): Promise<RegisterResult> => {
    try {
      setError(null);
      setLoading(true);
      const result = await publicService.register(data);
      if (result.sucesso && result.token) {
        const referralCode = result.referralLink || null;
        saveParticipantToken(data.campaignSlug, result.token, referralCode);
        setMyToken(result.token);
        setMyReferralCode(referralCode);
        setTotalEntries(result.totalEntries ?? 0);
      }
      return result;
    } catch (err) {
      return handleError(err);
    } finally {
      setLoading(false);
    }
  }, []);

  const completeEntry = useCallback(async (
    entryMethodId: number,
    value: string | null,
    extra?: EntryCompletionExtra,
  ): Promise<CompleteEntryResult> => {
    try {
      setError(null);
      if (!myToken) throw new Error('Not registered');
      const result = await publicService.completeEntry({
        token: myToken,
        entryId: entryMethodId,
        entryValue: value,
        ...(extra?.consent !== undefined ? { consent: extra.consent } : {}),
        ...(extra?.surveyAnswers !== undefined ? { surveyAnswers: extra.surveyAnswers } : {}),
      });
      if (result.sucesso) {
        const earned = result.entriesEarned ?? 0;
        // The answer (question, code, wallet) is kept with the completion for the card recap.
        setMyEntries((prev) => [...prev, toLocalClientEntry(entryMethodId, earned, result.completedAt ?? null, value)]);
        setTotalEntries((prev) => (typeof result.totalEntries === 'number' ? result.totalEntries : prev + earned));
      }
      return result;
    } catch (err) {
      return handleError(err);
    }
  }, [myToken]);

  const submitEntry = useCallback(async (
    entryMethodId: number,
    submission: EntrySubmissionInput,
  ): Promise<SubmitEntryResult> => {
    try {
      setError(null);
      if (!myToken) throw new Error('Not registered');
      const result = await publicService.submitEntry({
        token: myToken,
        entryId: entryMethodId,
        file: submission.file,
        orderNumber: submission.orderNumber ?? null,
      });
      if (result.sucesso) {
        // "Em análise": no points until the organizer approves it.
        setMyEntries((prev) => [
          ...prev,
          toLocalClientEntry(entryMethodId, 0, result.completedAt ?? null, null, result.status ?? 2),
        ]);
      }
      return result;
    } catch (err) {
      return handleError(err);
    }
  }, [myToken]);

  const loadLeaderboard = useCallback(async (slug: string, top: number = 10): Promise<void> => {
    try {
      setError(null);
      const result = await publicService.getLeaderboard(slug, top);
      setLeaderboard(result);
    } catch (err) {
      handleError(err);
    }
  }, []);

  const loadMyEntries = useCallback(async (token: string): Promise<void> => {
    try {
      setError(null);
      const result = await publicService.getMyEntries(token);
      setMyEntries(result);
      const total = result.reduce((sum, e) => sum + e.points, 0);
      setTotalEntries(total);
    } catch (err) {
      handleError(err);
    }
  }, []);

  const clearError = useCallback(() => { setError(null); }, []);

  const value: PublicCampaignContextType = {
    campaign, prizes, entryMethods, entries, leaderboard, myToken, myReferralCode, myEntries, totalEntries, loading, error,
    loadCampaign, register, completeEntry, submitEntry, loadLeaderboard, loadMyEntries, clearError,
  };

  return <PublicCampaignContext.Provider value={value}>{children}</PublicCampaignContext.Provider>;
};

export default PublicCampaignContext;
