import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { buttonClasses } from '../../Components/ui';

/** Cancellation page (feature 018): explains the validity and the losses; never a confirm modal. */
export const CANCEL_SUBSCRIPTION_URL = '/account/plan/cancel';

export interface CancelSubscriptionSectionProps {
  planName: string;
}

/**
 * "Cancelar assinatura" (docs/design/account-plan.md §4.7, docs/design/payment-wizard.md §11): last
 * block of the page, without a card background; the link opens `/account/plan/cancel`.
 */
export const CancelSubscriptionSection = ({ planName }: CancelSubscriptionSectionProps) => {
  const { t } = useTranslation();
  return (
    <section
      aria-labelledby="cancel-subscription-title"
      className="flex flex-col gap-4 rounded-lg border border-border p-5 md:flex-row md:items-center md:justify-between md:p-6 lg:col-span-12"
    >
      <div className="flex flex-col gap-1">
        <h2 id="cancel-subscription-title" className="text-base font-semibold">{t('billing.account.cancel')}</h2>
        <p className="max-w-2xl text-sm text-muted-foreground">{t('billing.account.cancelSectionText', { plan: planName })}</p>
      </div>
      <Link
        to={CANCEL_SUBSCRIPTION_URL}
        className={buttonClasses({
          variant: 'outline',
          className: 'w-full shrink-0 border-danger text-danger hover:bg-danger-subtle md:w-auto',
        })}
      >
        {t('billing.account.cancel')}
      </Link>
    </section>
  );
};

export default CancelSubscriptionSection;
