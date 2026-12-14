import { useEffect, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faArrowLeft } from '@fortawesome/free-solid-svg-icons';
import { Button, PageContainer, PageHeader, cn } from '../ui';
import Breadcrumb from '../Breadcrumb';
import { ACCOUNT_PLAN_URL } from './OrderPaymentView';

export interface ActionPageShellProps {
  /** Page title (h1) and last breadcrumb item. */
  title: string;
  /** Single column `max-w-2xl` (card, payer, cancel) or wide (plan change grid). */
  narrow?: boolean;
  children: ReactNode;
}

/**
 * Frame of the plan/payment action pages (docs/design/payment-wizard.md §2): breadcrumb
 * Painel › Meu plano › {página}, "Voltar para meu plano" and the document title. Never a modal.
 */
export const ActionPageShell = ({ title, narrow = false, children }: ActionPageShellProps) => {
  const { t } = useTranslation();

  useEffect(() => {
    const site = import.meta.env.VITE_WEBSITE_NAME || 'Viralt';
    document.title = `${title} · ${site}`;
  }, [title]);

  return (
    <PageContainer variant="wide" className="py-6 lg:py-8">
      <div className={cn('flex flex-col gap-6', narrow && 'mx-auto w-full max-w-2xl')}>
        <PageHeader
          title={title}
          breadcrumb={(
            <Breadcrumb
              className="mb-1"
              items={[
                { label: t('billing.wizard.breadcrumb.panel'), to: '/admin' },
                { label: t('billing.wizard.breadcrumb.plan'), to: ACCOUNT_PLAN_URL },
                { label: title },
              ]}
            />
          )}
          actions={(
            <Button asChild variant="ghost" size="sm" leftIcon={<FontAwesomeIcon icon={faArrowLeft} aria-hidden="true" />}>
              <Link to={ACCOUNT_PLAN_URL}>{t('billing.wizard.back.plan')}</Link>
            </Button>
          )}
        />
        {children}
      </div>
    </PageContainer>
  );
};

export default ActionPageShell;
