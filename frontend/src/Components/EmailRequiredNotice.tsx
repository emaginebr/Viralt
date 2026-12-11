import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faArrowLeft, faCircleCheck } from '@fortawesome/free-solid-svg-icons';
import { useAuth } from '../hooks/useAuth';
import {
  BOLD_MARK, EmailNoticeBanner, accountEmailNoticeTexts, withBoldValue,
} from './EmailConfirmationBanner';
import { PageContainer, PageHeader } from './ui/PageContainer';
import { Alert } from './ui/Alert';
import { Button } from './ui/Button';
import Breadcrumb, { type BreadcrumbItem } from './Breadcrumb';

type CheckResult = 'pending' | 'failed' | null;

/** Texts of the "Já confirmei" check (already translated). */
export interface EmailRequiredCheckTexts {
  checkAgain: string;
  checking: string;
  stillPending: string;
  checkFailed: string;
}

export interface EmailRequiredNoticeProps {
  /** Page h1 ("Nova campanha", "Nova marca"); also the last breadcrumb item. */
  pageTitle: string;
  /** Breadcrumb items before the current page (e.g. `[{ label: 'Campanhas', to: '/campaigns' }]`). */
  breadcrumbItems: BreadcrumbItem[];
  /** Line under the h1. */
  description: ReactNode;
  /** Title of the notice (accessible name of the region). */
  title: string;
  /**
   * Text of the notice, translated with `{ email: BOLD_MARK }`: the account e-mail is put in bold
   * where the mark is.
   */
  text: string;
  /** "Voltar" destination and label. */
  backTo: string;
  backLabel: string;
  /** "Já confirmei" texts; default: `campaignBuilder.emailRequired.*`. */
  checkTexts?: EmailRequiredCheckTexts;
  /** Prefix of the element ids of the banner. */
  idPrefix?: string;
}

/**
 * Page shown instead of a creation form while the organizer's e-mail is not confirmed (the API
 * answers 403 `EMAIL_NOT_CONFIRMED`): `/campaigns/new` and `/brands/new` (docs/design/brands.md
 * §5.10). Shows the account e-mail, the re-send of the confirmation link (same flow and rate limit
 * as the panel notice) and "Já confirmei", which reloads `GET api/auth/me`. A confirmation in another
 * tab also unlocks the page (the session is shared through `localStorage`).
 */
const EmailRequiredNotice = ({
  pageTitle,
  breadcrumbItems,
  description,
  title,
  text,
  backTo,
  backLabel,
  checkTexts,
  idPrefix = 'ecn',
}: EmailRequiredNoticeProps) => {
  const { t } = useTranslation();
  const { user, resendConfirmation, loadProfile } = useAuth();
  const [checking, setChecking] = useState(false);
  const [checkResult, setCheckResult] = useState<CheckResult>(null);
  const mountedRef = useRef(true);

  const labels: EmailRequiredCheckTexts = checkTexts ?? {
    checkAgain: t('campaignBuilder.emailRequired.checkAgain'),
    checking: t('campaignBuilder.emailRequired.checking'),
    stillPending: t('campaignBuilder.emailRequired.stillPending'),
    checkFailed: t('campaignBuilder.emailRequired.checkFailed'),
  };

  useEffect(() => {
    mountedRef.current = true;
    return () => { mountedRef.current = false; };
  }, []);

  // A confirmed e-mail switches the page to the form (this component unmounts); still here after a
  // successful answer means the e-mail is still not confirmed.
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
            items={[...breadcrumbItems, { label: pageTitle }]}
          />
        }
        title={pageTitle}
        description={description}
      />

      <div className="flex max-w-3xl flex-col gap-4">
        <EmailNoticeBanner
          idPrefix={idPrefix}
          variant="panel"
          title={title}
          text={withBoldValue(text, user?.email ?? '')}
          texts={accountEmailNoticeTexts(t)}
          onResend={resendConfirmation}
          onAlreadyConfirmed={() => { void loadProfile(); }}
        />

        <div className="flex flex-wrap items-center gap-2">
          <Button
            variant="secondary"
            onClick={() => { void checkAgain(); }}
            loading={checking}
            loadingText={labels.checking}
            leftIcon={<FontAwesomeIcon icon={faCircleCheck} aria-hidden="true" />}
          >
            {labels.checkAgain}
          </Button>
          <Button asChild variant="ghost" leftIcon={<FontAwesomeIcon icon={faArrowLeft} aria-hidden="true" />}>
            <Link to={backTo}>{backLabel}</Link>
          </Button>
        </div>

        {checkResult === 'pending' && <Alert variant="info">{labels.stillPending}</Alert>}
        {checkResult === 'failed' && <Alert variant="danger">{labels.checkFailed}</Alert>}
      </div>
    </PageContainer>
  );
};

export { BOLD_MARK };
export default EmailRequiredNotice;
