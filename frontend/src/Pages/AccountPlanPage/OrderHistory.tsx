import { useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCalendarDay, faReceipt } from '@fortawesome/free-solid-svg-icons';
import type { BillingOrder } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { Alert, Badge, Button, Card, buttonClasses, Skeleton, SkeletonGroup, Table, type TableColumn } from '../../Components/ui';
import { formatBrl, planName } from '../../Components/billing/planFormat';
import { formatBillingDate, isRenewalNotYetDue, orderStatusBadge, paymentMethodLabel } from '../../Components/billing/billingFormat';
import { badgeIcon, blockTitleClasses } from './planPageUtils';

export const ORDERS_PAGE_SIZE = 10;

/** PIX/boleto of a pending order: the `payment` step of the wizard (feature 018, never a modal). */
export const orderPaymentUrl = (orderId: number): string => `/account/plan/checkout?order=${orderId}`;

export interface OrderHistoryProps {
  /** Changes when the list must be reloaded (e.g. after a payment is confirmed). */
  reloadKey?: number;
}

const canViewPayment = (order: BillingOrder): boolean =>
  order.status === 'pending' && order.paymentMethod !== 'credit_card';

/** Renewal already generated for the next month (feature 019): "A vencer", never "Pendente". */
const isUpcoming = (order: BillingOrder): boolean => order.upcoming && order.status === 'pending';

/**
 * "Histórico de pagamentos" (docs/design/account-plan.md §4.6): table from 768 px, list below
 * (only one is displayed), empty state and "Carregar mais".
 */
export const OrderHistory = ({ reloadKey = 0 }: OrderHistoryProps) => {
  const { t, i18n } = useTranslation();
  const { listOrders } = useBilling();
  const [orders, setOrders] = useState<BillingOrder[]>([]);
  const [hasMore, setHasMore] = useState(false);
  const [state, setState] = useState<'loading' | 'ready' | 'failed'>('loading');
  const [loadingMore, setLoadingMore] = useState(false);

  const loadFirst = useCallback(async () => {
    setState('loading');
    try {
      const result = await listOrders(0, ORDERS_PAGE_SIZE);
      setOrders(result.items);
      setHasMore(result.hasMore);
      setState('ready');
    } catch {
      setState('failed');
    }
  }, [listOrders]);

  useEffect(() => { void loadFirst(); }, [loadFirst, reloadKey]);

  const loadMore = async () => {
    setLoadingMore(true);
    try {
      const result = await listOrders(orders.length, ORDERS_PAGE_SIZE);
      setOrders((previous) => [...previous, ...result.items.filter((item) => !previous.some((p) => p.orderId === item.orderId))]);
      setHasMore(result.hasMore);
    } catch {
      setState('failed');
    } finally {
      setLoadingMore(false);
    }
  };

  // An upcoming renewal is dated by its due date (when it will be charged), not by when it was generated.
  const dateOf = (order: BillingOrder) => formatBillingDate(
    isRenewalNotYetDue(order) ? order.dueDate ?? order.createdAt : order.paidAt ?? order.createdAt,
    i18n.language,
  );
  const descriptionOf = (order: BillingOrder) => t(`billing.history.kind.${order.kind}`, { plan: planName(t, order.planKey) });
  const statusOf = (order: BillingOrder) => {
    if (isRenewalNotYetDue(order)) {
      // Feature 019: a monthly charge before its due date is information ("Vence em"), not "Aguardando pagamento".
      return (
        <Badge variant="neutral" icon={<FontAwesomeIcon icon={faCalendarDay} />}>
          {t('billing.history.dueOn', { date: formatBillingDate(order.dueDate, i18n.language) })}
        </Badge>
      );
    }
    const variant = orderStatusBadge[order.status];
    return <Badge variant={variant} icon={badgeIcon(variant)}>{t(`billing.status.${order.status}`)}</Badge>;
  };
  const viewButton = (order: BillingOrder, className?: string) => (
    <Link to={orderPaymentUrl(order.orderId)} className={buttonClasses({ variant: 'outline', size: 'sm', className })}>
      {isUpcoming(order) ? t('billing.history.payEarly') : t('billing.history.viewPayment')}
    </Link>
  );

  const columns: TableColumn<BillingOrder>[] = [
    {
      key: 'date', header: t('billing.history.date'), rowHeader: true,
      accessor: (order) => <span className="font-normal text-muted-foreground tabular-nums">{dateOf(order)}</span>,
    },
    {
      key: 'description', header: t('billing.history.description'),
      accessor: (order) => <span className="font-semibold">{descriptionOf(order)}</span>,
    },
    { key: 'method', header: t('billing.history.method'), accessor: (order) => paymentMethodLabel(t, order.paymentMethod) || '—' },
    {
      key: 'amount', header: t('billing.history.amount'), numeric: true,
      accessor: (order) => <span className="font-semibold">{formatBrl(order.amount)}</span>,
    },
    { key: 'status', header: t('billing.history.status'), accessor: statusOf },
    {
      key: 'actions', header: <span className="sr-only">{t('billing.history.actions')}</span>, actions: true,
      accessor: (order) => (canViewPayment(order) ? viewButton(order) : null),
    },
  ];

  const emptyBlock = (
    <div className="flex flex-col items-center gap-3 px-5 py-10 text-center">
      <span className="grid size-14 place-items-center rounded-full bg-surface-2 text-xl text-muted-foreground" aria-hidden="true">
        <FontAwesomeIcon icon={faReceipt} />
      </span>
      <h3 className="font-semibold text-foreground">{t('billing.history.emptyTitle')}</h3>
      <p className="max-w-sm text-sm text-muted-foreground">{t('billing.history.emptyText')}</p>
    </div>
  );

  return (
    <Card as="section" aria-labelledby="order-history-title" className="overflow-hidden lg:col-span-12">
      <div className="px-5 pb-3 pt-5 md:px-6 md:pt-6">
        <h2 id="order-history-title" className={blockTitleClasses}>{t('billing.history.title')}</h2>
      </div>

      {state === 'failed' ? (
        <div className="px-5 pb-5 md:px-6 md:pb-6">
          <Alert
            variant="danger"
            title={t('billing.history.loadFailed')}
            action={<Button variant="outline" size="sm" onClick={() => { void loadFirst(); }}>{t('billing.tryAgain')}</Button>}
          />
        </div>
      ) : (
        <>
          <div className="hidden px-6 pb-6 md:block">
            <Table
              columns={columns}
              rows={orders}
              rowKey={(order) => order.orderId}
              caption={t('billing.history.title')}
              empty={emptyBlock}
              loading={state === 'loading'}
              loadingRows={3}
            />
          </div>

          {state === 'loading' ? (
            <SkeletonGroup label={t('billing.history.title')} className="flex flex-col gap-3 px-5 pb-5 md:hidden">
              {Array.from({ length: 3 }, (_, index) => <Skeleton key={index} className="h-16" />)}
            </SkeletonGroup>
          ) : orders.length === 0 ? (
            <div className="md:hidden">{emptyBlock}</div>
          ) : (
            <ul className="flex flex-col border-t border-border md:hidden" aria-label={t('billing.history.title')} data-testid="order-list">
              {orders.map((order) => (
                <li key={order.orderId} className="flex flex-col gap-2 border-b border-border px-5 py-4 last:border-0">
                  <div className="flex items-start justify-between gap-3">
                    <p className="font-semibold">{descriptionOf(order)}</p>
                    <p className="font-semibold tabular-nums">{formatBrl(order.amount)}</p>
                  </div>
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <p className="text-sm text-muted-foreground tabular-nums">
                      {dateOf(order)}{order.paymentMethod ? ` · ${paymentMethodLabel(t, order.paymentMethod)}` : ''}
                    </p>
                    {statusOf(order)}
                  </div>
                  {canViewPayment(order) && viewButton(order, 'w-full')}
                </li>
              ))}
            </ul>
          )}
        </>
      )}

      {hasMore && state === 'ready' && (
        <div className="border-t border-border p-4 md:px-6">
          <Button variant="outline" size="sm" className="w-full md:w-auto" loading={loadingMore} onClick={() => { void loadMore(); }}>
            {t('billing.history.loadMore')}
          </Button>
        </div>
      )}
    </Card>
  );
};

export default OrderHistory;
