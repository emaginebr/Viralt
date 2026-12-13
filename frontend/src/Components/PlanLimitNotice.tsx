import { useCallback } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { Alert, Badge, Button } from './ui';
import { isPlanLimitError } from '../Services/apiHelpers';
import type { PlanLimitKind } from '../types/billing';

/** Route of the plan page ("Ver planos"). */
export const PLAN_PAGE_URL = '/account/plan';

export interface PlanLimitNoticeProps {
  limit: PlanLimitKind;
  /** Plan maximum (campaigns/brands), used in the default text. */
  max?: number | null;
  /** API `mensagem`, preferred over the default text when present. */
  message?: string | null;
  id?: string;
  className?: string;
}

/**
 * Persistent notice of a plan limit (docs/design/pricing.md §5.1): `Alert warning` with the title of
 * the limit, the API message (or the default text) and "Ver planos" → `/account/plan`.
 */
export const PlanLimitNotice = ({ limit, max = null, message = null, id, className }: PlanLimitNoticeProps) => {
  const { t } = useTranslation();
  const body = message || t(`planLimit.${limit}.body`, { count: max ?? 0 });
  return (
    <div id={id} className={className}>
      <Alert
        variant="warning"
        title={t(`planLimit.${limit}.title`)}
        action={(
          <Button asChild size="sm" variant="primary">
            <Link to={PLAN_PAGE_URL}>{t('planLimit.seePlans')}</Link>
          </Button>
        )}
      >
        {body}
      </Alert>
    </div>
  );
};

export interface UsageCounterProps {
  current: number;
  /** null = unlimited: nothing is rendered. */
  max: number | null;
  /** Plural noun for the screen reader ("campanhas", "marcas"). */
  item: string;
  className?: string;
}

/** "X de Y" badge of the plan usage (docs/design/pricing.md §5.2); warning at/above the limit. */
export const UsageCounter = ({ current, max, item, className }: UsageCounterProps) => {
  const { t } = useTranslation();
  if (max === null) return null;
  const atLimit = current >= max;
  return (
    <Badge
      variant={atLimit ? 'warning' : 'neutral'}
      className={className}
      aria-label={t('planLimit.counterSr', { current, max, item })}
      data-testid="plan-usage-counter"
    >
      <span className="tabular-nums" aria-hidden="true">{t('planLimit.counter', { current, max })}</span>
    </Badge>
  );
};

/**
 * Toast of a 403 `PLAN_LIMIT_REACHED` (docs/design/pricing.md §5.1): `toast.warning` with the API
 * message and "Ver planos". Returns true when the error was a plan limit (handled).
 */
export const usePlanLimitToast = () => {
  const { t } = useTranslation();
  const navigate = useNavigate();
  return useCallback((err: unknown): boolean => {
    if (!isPlanLimitError(err)) return false;
    const limit = err.planLimit?.limit ?? null;
    const fallback = limit ? t(`planLimit.${limit}.title`) : t('planLimit.seePlans');
    toast.warning(err.message || fallback, {
      action: { label: t('planLimit.seePlans'), onClick: () => navigate(PLAN_PAGE_URL) },
    });
    return true;
  }, [t, navigate]);
};

export default PlanLimitNotice;
