import { useTranslation } from 'react-i18next';
import { Button } from '../../Components/ui';

export interface CancelSubscriptionSectionProps {
  planName: string;
  onCancel: () => void;
  canceling: boolean;
}

/**
 * "Cancelar assinatura" (docs/design/account-plan.md §4.7): last block of the page, without a card
 * background; the click opens the same `useConfirm` `danger` as before (in `index.tsx`).
 */
export const CancelSubscriptionSection = ({ planName, onCancel, canceling }: CancelSubscriptionSectionProps) => {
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
      <Button
        variant="outline"
        className="w-full shrink-0 border-danger text-danger hover:bg-danger-subtle md:w-auto"
        loading={canceling}
        onClick={onCancel}
      >
        {t('billing.account.cancel')}
      </Button>
    </section>
  );
};

export default CancelSubscriptionSection;
