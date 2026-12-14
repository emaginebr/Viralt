import { forwardRef, type ReactNode } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faArrowLeft, faArrowRight } from '@fortawesome/free-solid-svg-icons';
import { useTranslation } from 'react-i18next';
import { Button, Card } from '../ui';

export interface WizardPanelProps {
  title: ReactNode;
  description?: ReactNode;
  children?: ReactNode;
  footer?: ReactNode;
  /** Id of the `h2` (the section is labelled by it). */
  titleId?: string;
  'data-testid'?: string;
}

/**
 * Card of one wizard step or action page (docs/design/payment-wizard.md §2, feature 018). The `h2`
 * takes the focus on every step change (`tabIndex={-1}`, ref forwarded). Never a modal.
 */
export const WizardPanel = forwardRef<HTMLHeadingElement, WizardPanelProps>(
  ({ title, description, children, footer, titleId = 'wizard-step-title', 'data-testid': testId }, ref) => (
    <Card as="section" aria-labelledby={titleId} className="flex flex-col gap-5 p-5 md:p-6" data-testid={testId}>
      <header className="flex flex-col gap-1">
        <h2 id={titleId} ref={ref} tabIndex={-1} className="font-display text-2xl font-bold outline-none">
          {title}
        </h2>
        {description && <p className="text-sm text-muted-foreground">{description}</p>}
      </header>
      {children}
      {footer}
    </Card>
  ),
);
WizardPanel.displayName = 'WizardPanel';

export interface WizardActionsProps {
  /** "Voltar" (omitted on the first step and on `done`). */
  back?: () => void;
  backLabel?: string;
  /** "Continuar"; omit when the step's own button submits (forms). */
  next?: () => void;
  nextLabel?: string;
  nextType?: 'button' | 'submit';
  /** Form id when `nextType="submit"` lives outside the form. */
  form?: string;
  loading?: boolean;
  nextDisabled?: boolean;
}

/**
 * Footer of a step (docs/design/payment-wizard.md §5): "Voltar" ghost on the left, "Continuar"
 * primary lg on the right; on phones "Continuar" comes first (`flex-col-reverse`), same DOM order.
 */
export const WizardActions = ({
  back, backLabel, next, nextLabel, nextType = 'button', form, loading = false, nextDisabled = false,
}: WizardActionsProps) => {
  const { t } = useTranslation();
  const showNext = Boolean(next) || nextType === 'submit';
  return (
    <div className="flex flex-col-reverse gap-3 border-t border-border pt-5 sm:flex-row sm:items-center sm:justify-between">
      {back ? (
        <Button
          type="button"
          variant="ghost"
          disabled={loading}
          leftIcon={<FontAwesomeIcon icon={faArrowLeft} aria-hidden="true" />}
          onClick={back}
        >
          {backLabel ?? t('billing.wizard.actions.back')}
        </Button>
      ) : <span aria-hidden="true" className="hidden sm:block" />}
      {showNext && (
        <Button
          type={nextType}
          form={form}
          variant="primary"
          size="lg"
          className="w-full sm:w-auto"
          loading={loading}
          disabled={nextDisabled || loading}
          rightIcon={<FontAwesomeIcon icon={faArrowRight} aria-hidden="true" />}
          onClick={nextType === 'button' ? next : undefined}
        >
          {nextLabel ?? t('billing.wizard.actions.next')}
        </Button>
      )}
    </div>
  );
};

export default WizardPanel;
