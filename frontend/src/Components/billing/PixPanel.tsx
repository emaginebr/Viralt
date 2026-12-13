import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCheck, faCopy } from '@fortawesome/free-solid-svg-icons';
import type { CheckoutPix } from '../../types/billing';
import { Button, Card } from '../ui';
import { formatBrl } from './planFormat';
import { formatBillingDateTime } from './billingFormat';

export interface PixPanelProps {
  pix: CheckoutPix;
  amount: number;
}

/** PIX of the order (docs/design/pricing.md §4.7): QR Code, "Copiar código PIX", amount and expiry. */
export const PixPanel = ({ pix, amount }: PixPanelProps) => {
  const { t, i18n } = useTranslation();
  const [copied, setCopied] = useState(false);
  const timer = useRef<number | null>(null);
  const expires = formatBillingDateTime(pix.expiresAt, i18n.language);
  const value = formatBrl(amount);

  useEffect(() => () => { if (timer.current) window.clearTimeout(timer.current); }, []);

  const copy = async (): Promise<void> => {
    try {
      await navigator.clipboard.writeText(pix.copyPaste);
      setCopied(true);
      toast.success(t('billing.pix.copiedToast'));
      if (timer.current) window.clearTimeout(timer.current);
      timer.current = window.setTimeout(() => setCopied(false), 2000);
    } catch {
      toast.error(t('billing.pix.copyFailed'));
    }
  };

  return (
    <Card as="section" aria-labelledby="pix-panel-title" className="flex flex-col items-center gap-4 p-5 text-center sm:flex-row sm:items-start sm:text-left">
      {pix.qrCodeImage && (
        <img
          src={pix.qrCodeImage}
          alt={t('billing.pix.qrAlt', { amount: value })}
          width={224}
          height={224}
          className="size-56 shrink-0 rounded-lg border border-border bg-white p-2"
        />
      )}
      <div className="flex w-full min-w-0 flex-col gap-3">
        <h3 id="pix-panel-title" className="font-display text-lg font-semibold">{t('billing.pix.title')}</h3>
        <p className="font-display text-3xl font-bold tabular-nums">{value}</p>
        {expires && <p className="text-sm text-muted-foreground">{t('billing.pix.expiresAt', { date: expires })}</p>}
        <div>
          <label htmlFor="pix-copy-paste" className="mb-1 block text-sm font-semibold">{t('billing.pix.copyPasteLabel')}</label>
          <textarea
            id="pix-copy-paste"
            readOnly
            rows={3}
            value={pix.copyPaste}
            onFocus={(event) => event.currentTarget.select()}
            className="block w-full resize-none rounded-md border border-input bg-background p-2 font-mono text-xs break-all"
          />
        </div>
        <Button
          variant="secondary"
          onClick={() => { void copy(); }}
          leftIcon={<FontAwesomeIcon icon={copied ? faCheck : faCopy} aria-hidden="true" />}
        >
          {copied ? t('billing.pix.copied') : t('billing.pix.copy')}
        </Button>
        <p className="text-sm text-muted-foreground">{t('billing.pix.steps')}</p>
      </div>
    </Card>
  );
};

export default PixPanel;
