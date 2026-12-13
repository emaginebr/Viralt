import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCheck, faCopy, faFilePdf } from '@fortawesome/free-solid-svg-icons';
import type { CheckoutBoleto } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { Button } from '../ui';
import { formatBrl } from './planFormat';
import { formatBillingDate } from './billingFormat';

export interface BoletoPanelProps {
  orderId: number;
  boleto: CheckoutBoleto;
  amount: number;
  dueDate: string | null;
}

/**
 * Boleto of the order (docs/design/pricing.md §4.8): digitable line + PDF. The PDF is fetched from
 * the API itself with the user token (`fetch` + `blob`), never an external link.
 */
export const BoletoPanel = ({ orderId, boleto, amount, dueDate }: BoletoPanelProps) => {
  const { t, i18n } = useTranslation();
  const { downloadBoleto } = useBilling();
  const [copied, setCopied] = useState(false);
  const [downloading, setDownloading] = useState(false);
  const due = formatBillingDate(dueDate, i18n.language);

  const copy = async (): Promise<void> => {
    try {
      await navigator.clipboard.writeText(boleto.digitableLine);
      setCopied(true);
      window.setTimeout(() => setCopied(false), 3000);
    } catch {
      setCopied(false);
    }
  };

  const download = async (): Promise<void> => {
    setDownloading(true);
    try {
      const blob = await downloadBoleto(orderId);
      const url = URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = url;
      link.download = `boleto-${orderId}.pdf`;
      document.body.appendChild(link);
      link.click();
      link.remove();
      window.setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch {
      toast.error(t('billing.boleto.downloadFailed'));
    } finally {
      setDownloading(false);
    }
  };

  return (
    <section aria-labelledby="boleto-panel-title" className="flex flex-col gap-4 rounded-lg border border-border bg-surface p-5">
      <h3 id="boleto-panel-title" className="font-display text-lg font-semibold">{t('billing.boleto.title')}</h3>
      <dl className="grid grid-cols-2 gap-2 text-sm">
        <dt className="text-muted-foreground">{t('billing.boleto.amount')}</dt>
        <dd className="text-right font-semibold tabular-nums">{formatBrl(amount)}</dd>
        {due && (
          <>
            <dt className="text-muted-foreground">{t('billing.boleto.dueDate')}</dt>
            <dd className="text-right font-semibold tabular-nums">{due}</dd>
          </>
        )}
      </dl>
      <div>
        <label htmlFor="boleto-line" className="mb-1 block text-sm font-semibold">{t('billing.boleto.lineLabel')}</label>
        <textarea
          id="boleto-line"
          readOnly
          rows={2}
          value={boleto.digitableLine}
          onFocus={(event) => event.currentTarget.select()}
          className="block w-full resize-none rounded-md border border-input bg-background p-2 font-mono text-sm tabular-nums break-all"
        />
      </div>
      <div className="flex flex-col gap-3 sm:flex-row">
        <Button
          variant="secondary"
          className="sm:flex-1"
          onClick={() => { void copy(); }}
          leftIcon={<FontAwesomeIcon icon={copied ? faCheck : faCopy} aria-hidden="true" />}
        >
          {copied ? t('billing.boleto.copied') : t('billing.boleto.copy')}
        </Button>
        <Button
          variant="outline"
          className="sm:flex-1"
          onClick={() => { void download(); }}
          loading={downloading}
          leftIcon={<FontAwesomeIcon icon={faFilePdf} aria-hidden="true" />}
        >
          {t('billing.boleto.download')}
        </Button>
      </div>
      <p className="text-sm text-muted-foreground">{t('billing.boleto.hint')}</p>
      <span className="sr-only" role="status" aria-live="polite">{copied ? t('billing.boleto.copied') : ''}</span>
    </section>
  );
};

export default BoletoPanel;
