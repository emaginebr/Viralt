import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faArrowLeft, faCircleCheck } from '@fortawesome/free-solid-svg-icons';
import { useAuth } from '../../hooks/useAuth';
import {
  BOLD_MARK, EmailNoticeBanner, accountEmailNoticeTexts, withBoldValue,
} from '../../Components/EmailConfirmationBanner';
import { PageContainer, PageHeader } from '../../Components/ui/PageContainer';
import { Alert } from '../../Components/ui/Alert';
import { Button } from '../../Components/ui/Button';
import Breadcrumb from '../../Components/Breadcrumb';

type CheckResult = 'pending' | 'failed' | null;

/**
 * `/campaigns/new` while the organizer's e-mail is not confirmed: creating a campaign is refused by
 * the API (403 `EMAIL_NOT_CONFIRMED`), so the builder is replaced by this notice with the account
 * e-mail, the re-send of the confirmation link (same flow and rate limit as the panel notice) and
 * "Já confirmei", which reloads `GET api/auth/me`. A confirmation in another tab also unlocks the
 * page (the session is shared through `localStorage`).
 */
const EmailRequiredNotice = () => {
  const { t } = useTranslation();
  const { user, resendConfirmation, loadProfile } = useAuth();
  const [checking, setChecking] = useState(false);
  const [checkResult, setCheckResult] = useState<CheckResult>(null);
  const mountedRef = useRef(true);

  useEffect(() => {
    mountedRef.current = true;
    return () => { mountedRef.current = false; };
  }, []);

  const pageTitle = t('campaignBuilder.newTitle');

  // A confirmed e-mail switches the page to the builder (this component unmounts); still here
  // after a successful answer means the e-mail is still not confirmed.
  const checkAgain = async () => {
    if (checking) return;
    setChecking(true);
    setCheckResult(null);
    const result = await loadProfile();
    if (!mountedRef.current) return;
    setChecking(false);
    setCheckResult(result.sucesso ? 'pending' : 'failed');
  };

  return (
    <PageContainer>
      <PageHeader
        breadcrumb={
          <Breadcrumb
            className="mb-1"
            label={t('shared.breadcrumb')}
            items={[
              { label: t('layout.nav.campaigns'), to: '/campaigns' },
              { label: pageTitle },
            ]}
          />
        }
        title={pageTitle}
        description={t('campaignBuilder.emailRequired.description')}
      />

      <div className="flex max-w-3xl flex-col gap-4">
        <EmailNoticeBanner
          idPrefix="ecn"
          variant="panel"
          title={t('campaignBuilder.emailRequired.title')}
          text={withBoldValue(t('campaignBuilder.emailRequired.text', { email: BOLD_MARK }), user?.email ?? '')}
          texts={accountEmailNoticeTexts(t)}
          onResend={resendConfirmation}
          onAlreadyConfirmed={() => { void loadProfile(); }}
        />

        <div className="flex flex-wrap items-center gap-2">
          <Button
            variant="secondary"
            onClick={() => { void checkAgain(); }}
            loading={checking}
            loadingText={t('campaignBuilder.emailRequired.checking')}
            leftIcon={<FontAwesomeIcon icon={faCircleCheck} aria-hidden="true" />}
          >
            {t('campaignBuilder.emailRequired.checkAgain')}
          </Button>
          <Button asChild variant="ghost" leftIcon={<FontAwesomeIcon icon={faArrowLeft} aria-hidden="true" />}>
            <Link to="/campaigns">{t('campaignBuilder.emailRequired.back')}</Link>
          </Button>
        </div>

        {checkResult === 'pending' && (
          <Alert variant="info">{t('campaignBuilder.emailRequired.stillPending')}</Alert>
        )}
        {checkResult === 'failed' && (
          <Alert variant="danger">{t('campaignBuilder.emailRequired.checkFailed')}</Alert>
        )}
      </div>
    </PageContainer>
  );
};

export default EmailRequiredNotice;
