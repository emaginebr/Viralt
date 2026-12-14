import { lazy, Suspense } from "react";
import { Routes, Route } from "react-router-dom";
import { AuthProvider } from './Contexts/AuthContext';
import { ImageProvider } from './Contexts/ImageContext';
import { BrandProvider } from './Contexts/BrandContext';
import { TeamProvider } from './Contexts/TeamContext';
import { BillingProvider } from './Contexts/BillingContext';
import { CampaignProvider } from './Contexts/CampaignContext';
import { ClientProvider } from './Contexts/ClientContext';
import { PrizeProvider } from './Contexts/PrizeContext';
import { CampaignEntryProvider } from './Contexts/CampaignEntryContext';
import { WinnerProvider } from './Contexts/WinnerContext';
import { PublicCampaignProvider } from './Contexts/PublicCampaignContext';
import { AccessTokenProvider } from './Contexts/AccessTokenContext';
import RouteFallback from './Components/RouteFallback';
import RequireAuth from './Components/RequireAuth';
import { ConfirmProvider } from './Components/ui/ConfirmModal';
import { Toaster } from './Components/ui/Toaster';

// T046 (SC-005): every route is code-split, so /c/:slug and /widget/:slug do not download the
// panel shell (Header -> ImageModal -> react-image-crop) or the HomePage.
const Layout = lazy(() => import('./Components/Layout'));
const HomePage = lazy(() => import('./Pages/HomePage'));
const UserPage = lazy(() => import('./Pages/UserPage'));
const PasswordPage = lazy(() => import('./Pages/PasswordPage'));
const AccessTokenPage = lazy(() => import('./Pages/AccessTokenPage'));
const LoginPage = lazy(() => import('./Pages/LoginPage'));
const RecoveryPage = lazy(() => import('./Pages/RecoveryPage'));
const ResetPasswordPage = lazy(() => import('./Pages/ResetPasswordPage'));
const DashboardPage = lazy(() => import('./Pages/DashboardPage'));
const Error404Page = lazy(() => import('./Pages/Error404Page'));
const BrandListPage = lazy(() => import('./Pages/BrandListPage'));
const BrandFormPage = lazy(() => import('./Pages/BrandFormPage'));
const CampaignSearchPage = lazy(() => import('./Pages/CampaignSearchPage'));
const CampaignBuilderPage = lazy(() => import('./Pages/CampaignBuilderPage'));
const CampaignDetailPage = lazy(() => import('./Pages/CampaignDetailPage'));
const ParticipantListPage = lazy(() => import('./Pages/ParticipantListPage'));
const SubmissionModerationPage = lazy(() => import('./Pages/SubmissionModerationPage'));
const WinnerSelectionPage = lazy(() => import('./Pages/WinnerSelectionPage'));
const WidgetPage = lazy(() => import('./Pages/WidgetPage'));
const PublicCampaignPage = lazy(() => import('./Pages/PublicCampaignPage'));
const ConfirmParticipantEmailPage = lazy(() => import('./Pages/ConfirmParticipantEmailPage'));
const ConfirmAccountEmailPage = lazy(() => import('./Pages/ConfirmAccountEmailPage'));
const TeamPage = lazy(() => import('./Pages/TeamPage'));
const InviteAcceptPage = lazy(() => import('./Pages/InviteAcceptPage'));
const AccountPlanPage = lazy(() => import('./Pages/AccountPlanPage'));
const CheckoutPage = lazy(() => import('./Pages/CheckoutPage'));
const PlanChangePage = lazy(() => import('./Pages/PlanChangePage'));
const CardChangePage = lazy(() => import('./Pages/CardChangePage'));
const PayerEditPage = lazy(() => import('./Pages/PayerEditPage'));
const CancelSubscriptionPage = lazy(() => import('./Pages/CancelSubscriptionPage'));

/**
 * Provider chain: AuthProvider (session, 401 redirect; needs the Router) → Image → Brand →
 * Team → Billing → Campaign → Client → Prize → CampaignEntry → Winner → PublicCampaign → AccessToken → Confirm.
 */
function App() {
  return (
    <AuthProvider>
      <ImageProvider>
        <BrandProvider>
        <TeamProvider>
        <BillingProvider>
        <CampaignProvider>
          <ClientProvider>
            <PrizeProvider>
              <CampaignEntryProvider>
                <WinnerProvider>
                  <PublicCampaignProvider>
                    <AccessTokenProvider>
                    <ConfirmProvider>
                      <Suspense fallback={<RouteFallback />}>
                        <Routes>
                          <Route path="/" element={<Layout />}>
                            <Route index element={<HomePage />} />
                            {/* Organizer panel: requires a session (RequireAuth → /account/login?returnUrl=) */}
                            <Route element={<RequireAuth />}>
                              {/* Feature 014: brands of the organizer */}
                              <Route path="brands">
                                <Route index element={<BrandListPage />} />
                                <Route path="new" element={<BrandFormPage />} />
                                <Route path=":brandId" element={<BrandFormPage />} />
                              </Route>
                              <Route path="campaigns">
                                <Route index element={<CampaignSearchPage />} />
                                <Route path="new" element={<CampaignBuilderPage />} />
                                <Route path=":campaignId" element={<CampaignDetailPage />} />
                                <Route path=":campaignId/edit" element={<CampaignBuilderPage />} />
                                <Route path=":campaignId/participants" element={<ParticipantListPage />} />
                                <Route path=":campaignId/submissions" element={<SubmissionModerationPage />} />
                                <Route path=":campaignId/winners" element={<WinnerSelectionPage />} />
                              </Route>
                              {/* Feature 016: the organizer's team and invites */}
                              <Route path="team" element={<TeamPage />} />
                              <Route path="admin">
                                <Route index element={<DashboardPage />} />
                                <Route path="dashboard" element={<DashboardPage />} />
                              </Route>
                              <Route path="account/edit-account" element={<UserPage />} />
                              <Route path="account/change-password" element={<PasswordPage />} />
                              {/* Feature 013: personal access tokens + MCP "how to use" */}
                              <Route path="account/access-tokens" element={<AccessTokenPage />} />
                              {/* Feature 017/018: plan and payments — wizard and action pages, never modals */}
                              <Route path="account/plan" element={<AccountPlanPage />} />
                              <Route path="account/plan/checkout" element={<CheckoutPage />} />
                              <Route path="account/plan/change" element={<PlanChangePage />} />
                              <Route path="account/plan/card" element={<CardChangePage />} />
                              <Route path="account/plan/payer" element={<PayerEditPage />} />
                              <Route path="account/plan/cancel" element={<CancelSubscriptionPage />} />
                            </Route>
                            <Route path="account">
                              <Route index element={<LoginPage />} />
                              <Route path="login" element={<LoginPage />} />
                              <Route path="new-account" element={<UserPage />} />
                              <Route path="recovery-password" element={<RecoveryPage />} />
                              <Route path="reset-password" element={<ResetPasswordPage />} />
                              {/* Feature 010: link of the account e-mail (public: signed in or not) */}
                              <Route path="confirm-email" element={<ConfirmAccountEmailPage />} />
                            </Route>
                            {/* Feature 016: public landing of a team invite (signed in or not) */}
                            <Route path="invite/:token" element={<InviteAcceptPage />} />
                          </Route>
                          <Route path="c/:slug" element={<PublicCampaignPage />} />
                          {/* Feature 010: link of the participant e-mail (inside the campaign theme) */}
                          <Route path="c/:slug/confirm-email" element={<ConfirmParticipantEmailPage />} />
                          <Route path="widget/:slug" element={<WidgetPage />} />
                          <Route path="*" element={<Error404Page />} />
                        </Routes>
                      </Suspense>
                    </ConfirmProvider>
                    </AccessTokenProvider>
                    <Toaster />
                  </PublicCampaignProvider>
                </WinnerProvider>
              </CampaignEntryProvider>
            </PrizeProvider>
          </ClientProvider>
        </CampaignProvider>
        </BillingProvider>
        </TeamProvider>
        </BrandProvider>
      </ImageProvider>
    </AuthProvider>
  );
}

export default App;
