import { useCallback, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCircleInfo } from '@fortawesome/free-solid-svg-icons';
import { Button, Modal, ModalClose, useConfirm } from '../../Components/ui';
import { useBrand } from '../../hooks/useBrand';
import { brandErrorCode, brandErrorMessage } from '../../Services/brandErrors';
import type { BrandInfo } from '../../types/brand';

export interface BrandDeleteCallbacks {
  /** The brand was deleted. */
  onDeleted?: (brand: BrandInfo) => void;
  /** The server state changed (BRAND_HAS_CAMPAIGNS / BRAND_NOT_FOUND race): reload the data. */
  onStale?: () => void;
}

/**
 * Deletion of a brand (docs/design/brands.md §4.6): with campaigns, an informative modal (never a
 * destructive confirmation); without, `useConfirm` destructive, then `toast.success`. Returns the
 * request function and the modal element to render.
 */
export const useBrandDelete = ({ onDeleted, onStale }: BrandDeleteCallbacks = {}) => {
  const { t } = useTranslation();
  const confirm = useConfirm();
  const { deleteBrand } = useBrand();
  const [blocked, setBlocked] = useState<BrandInfo | null>(null);
  const [deleting, setDeleting] = useState<boolean>(false);

  const requestDelete = useCallback(async (brand: BrandInfo): Promise<void> => {
    if (brand.campaignCount > 0) {
      setBlocked(brand);
      return;
    }
    const accepted = await confirm({
      tone: 'danger',
      title: t('brands.delete.confirmTitle', { name: brand.name }),
      description: t('brands.delete.confirmText'),
      confirmLabel: t('brands.delete.confirm'),
      cancelLabel: t('brands.form.cancel'),
    });
    if (!accepted) return;
    setDeleting(true);
    try {
      const result = await deleteBrand(brand.brandId);
      if (!result.sucesso) {
        toast.error(result.mensagem || t('brands.errors.generic'));
        return;
      }
      toast.success(t('brands.delete.deleted'));
      onDeleted?.(brand);
    } catch (err) {
      const code = brandErrorCode(err);
      if (code === 'BRAND_NOT_FOUND') {
        toast.error(t('brands.delete.notFound'));
        onStale?.();
        return;
      }
      toast.error(brandErrorMessage(t, err));
      if (code === 'BRAND_HAS_CAMPAIGNS') onStale?.();
    } finally {
      setDeleting(false);
    }
  }, [confirm, deleteBrand, onDeleted, onStale, t]);

  const modal: ReactNode = (
    <Modal
      open={blocked !== null}
      onOpenChange={(open) => { if (!open) setBlocked(null); }}
      size="sm"
      title={(
        <span className="flex items-start gap-3">
          <FontAwesomeIcon icon={faCircleInfo} className="mt-1 text-info" aria-hidden="true" />
          <span>{t('brands.delete.blockedTitle', { name: blocked?.name ?? '' })}</span>
        </span>
      )}
      description={t('brands.delete.blockedText', { count: blocked?.campaignCount ?? 0 })}
      closeLabel={t('shared.close')}
      footer={(
        <ModalClose asChild>
          <Button variant="outline">{t('brands.delete.blockedOk')}</Button>
        </ModalClose>
      )}
    />
  );

  return { requestDelete, deleting, modal };
};

export default useBrandDelete;
