import { useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { BillingOrder } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { Alert, Badge, Button, Card, CardContent, Table, type TableColumn } from '../../Components/ui';
import { formatBrl, planName } from '../../Components/billing/planFormat';
import { formatBillingDate, orderStatusBadge, paymentMethodLabel } from '../../Components/billing/billingFormat';

export const ORDERS_PAGE_SIZE = 10;

export interface OrderHistoryProps {
  /** Opens the PIX/boleto of a pending order (with the polling). */
  onViewPayment: (orderId: number) => void;
  /** Changes when the list must be reloaded (e.g. after a payment is confirmed). */
  reloadKey?: number;
}

/** "Histórico de pagamentos" (docs/design/pricing.md §3.8): paged with "Carregar mais". */
export const OrderHistory = ({ onViewPayment, reloadKey = 0 }: OrderHistoryProps) => {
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

  const columns: TableColumn<BillingOrder>[] = [
    { key: 'date', header: t('billing.history.date'), rowHeader: true, accessor: (order) => formatBillingDate(order.paidAt ?? order.createdAt, i18n.language) },
    {
      key: 'description', header: t('billing.history.description'),
      accessor: (order) => t(`billing.history.kind.${order.kind}`, { plan: planName(t, order.planKey) }),
    },
    { key: 'method', header: t('billing.history.method'), accessor: (order) => paymentMethodLabel(t, order.paymentMethod) || '—' },
    { key: 'amount', header: t('billing.history.amount'), numeric: true, accessor: (order) => formatBrl(order.amount) },
    {
      key: 'status', header: t('billing.history.status'),
      accessor: (order) => <Badge variant={orderStatusBadge[order.status]}>{t(`billing.status.${order.status}`)}</Badge>,
    },
    {
      key: 'actions', header: t('billing.history.actions'), actions: true,
      accessor: (order) => (order.status === 'pending' && order.paymentMethod !== 'credit_card' ? (
        <Button variant="outline" size="sm" onClick={() => onViewPayment(order.orderId)}>
          {t('billing.history.viewPayment')}
        </Button>
      ) : null),
    },
  ];

  return (
    <Card as="section" aria-labelledby="order-history-title">
      <CardContent className="flex flex-col gap-4">
        <h2 id="order-history-title" className="font-display text-xl font-semibold">{t('billing.history.title')}</h2>
        {state === 'failed' ? (
          <Alert
            variant="danger"
            title={t('billing.history.loadFailed')}
            action={<Button variant="outline" size="sm" onClick={() => { void loadFirst(); }}>{t('billing.tryAgain')}</Button>}
          />
        ) : (
          <Table
            columns={columns}
            rows={orders}
            rowKey={(order) => order.orderId}
            caption={t('billing.history.title')}
            empty={t('billing.history.empty')}
            loading={state === 'loading'}
            loadingRows={3}
          />
        )}
        {hasMore && state === 'ready' && (
          <div>
            <Button variant="outline" loading={loadingMore} onClick={() => { void loadMore(); }}>{t('billing.history.loadMore')}</Button>
          </div>
        )}
      </CardContent>
    </Card>
  );
};

export default OrderHistory;
