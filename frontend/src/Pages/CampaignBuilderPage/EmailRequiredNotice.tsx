import { useTranslation } from 'react-i18next';
import SharedEmailRequiredNotice, { BOLD_MARK } from '../../Components/EmailRequiredNotice';

/**
 * `/campaigns/new` while the organizer's e-mail is not confirmed: creating a campaign is refused by
 * the API (403 `EMAIL_NOT_CONFIRMED`), so the builder is replaced by the shared notice
 * (`Components/EmailRequiredNotice`) with the campaign texts.
 */
const EmailRequiredNotice = () => {
  const { t } = useTranslation();
  return (
    <SharedEmailRequiredNotice
      pageTitle={t('campaignBuilder.newTitle')}
      breadcrumbItems={[{ label: t('layout.nav.campaigns'), to: '/campaigns' }]}
      description={t('campaignBuilder.emailRequired.description')}
      title={t('campaignBuilder.emailRequired.title')}
      text={t('campaignBuilder.emailRequired.text', { email: BOLD_MARK })}
      backTo="/campaigns"
      backLabel={t('campaignBuilder.emailRequired.back')}
    />
  );
};

export default EmailRequiredNotice;
