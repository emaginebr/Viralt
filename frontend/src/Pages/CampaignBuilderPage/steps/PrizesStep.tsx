import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faPlus, faTrash, faTrophy } from '@fortawesome/free-solid-svg-icons';
import { Input } from '../../../Components/ui/Input';
import { Textarea } from '../../../Components/ui/Textarea';
import { Select } from '../../../Components/ui/Select';
import { Button } from '../../../Components/ui/Button';
import { ImageUpload } from '../../../Components/ui/ImageUpload';
import type { PrizeFormItem } from '../../../types/campaignBuilder';
import type { ImageValue } from '../../../types/image';

const PRIZE_TYPES = [
  { value: 0, key: 'physical' },
  { value: 1, key: 'digital' },
  { value: 2, key: 'coupon' },
];

/** Text/number fields of a prize (the image has its own callback: it is an `ImageValue`). */
export type PrizeField = 'title' | 'description' | 'quantity' | 'prizeType' | 'couponCode' | 'sortOrder';

export interface PrizesStepProps {
  items: PrizeFormItem[];
  onAdd: () => void;
  onRemove: (key: number) => void;
  onUpdate: (key: number, field: PrizeField, value: string | number) => void;
  /** Prize image uploaded or removed (stable: an upload may end after the step unmounts). */
  onImageChange: (key: number, value: ImageValue | null) => void;
  /** Image upload started/ended (the builder blocks saving while one is running, FR-014). */
  onUploadingChange?: (uploading: boolean) => void;
}

/** "Adicionar prêmio" button of the step header (only when the list is not empty). */
export const AddPrizeButton = ({ onAdd }: Pick<PrizesStepProps, 'onAdd'>) => {
  const { t } = useTranslation();
  return (
    <Button variant="outline" size="sm" onClick={onAdd} leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}>
      {t('campaignBuilder.prizes.add')}
    </Button>
  );
};

/** Step "Prêmios": inline list of prizes. */
const PrizesStep = ({ items, onAdd, onRemove, onUpdate, onImageChange, onUploadingChange }: PrizesStepProps) => {
  const { t } = useTranslation();

  if (items.length === 0) {
    return (
      <div className="flex flex-col items-center gap-3 rounded-md border-2 border-dashed border-input px-4 py-8 text-center text-muted-foreground">
        <FontAwesomeIcon icon={faTrophy} className="text-2xl" aria-hidden="true" />
        <p>{t('campaignBuilder.prizes.empty')}</p>
        <AddPrizeButton onAdd={onAdd} />
      </div>
    );
  }

  return (
    <ol className="flex flex-col gap-4">
      {items.map((prize, idx) => {
        const prizeName = prize.title || t('campaignBuilder.prizes.prizeNumber', { number: idx + 1 });
        return (
          <li key={prize.key}>
            <fieldset className="min-w-0 rounded-md border border-border p-4">
              <legend className="px-1 font-display text-base font-bold">
                {t('campaignBuilder.prizes.prizeNumber', { number: idx + 1 })}
              </legend>
              <div className="flex justify-end">
                <Button
                  variant="ghost"
                  size="sm"
                  className="text-danger hover:bg-danger-subtle"
                  onClick={() => onRemove(prize.key)}
                  aria-label={t('campaignBuilder.prizes.removeNamed', { name: prizeName })}
                  leftIcon={<FontAwesomeIcon icon={faTrash} aria-hidden="true" />}
                >
                  {t('campaignBuilder.prizes.remove')}
                </Button>
              </div>
              <div className="flex flex-col gap-4">
                <div className="grid gap-4 @xl/form:grid-cols-[minmax(0,2fr)_minmax(0,1fr)_minmax(0,1fr)]">
                  <Input
                    label={t('campaignBuilder.prizes.title')}
                    value={prize.title}
                    onChange={(e) => onUpdate(prize.key, 'title', e.target.value)}
                  />
                  <Input
                    type="number"
                    min={1}
                    className="tabular-nums"
                    label={t('campaignBuilder.prizes.quantity')}
                    value={prize.quantity}
                    onChange={(e) => onUpdate(prize.key, 'quantity', parseInt(e.target.value, 10) || 1)}
                  />
                  <Select
                    label={t('campaignBuilder.prizes.type')}
                    value={prize.prizeType}
                    onChange={(e) => onUpdate(prize.key, 'prizeType', parseInt(e.target.value, 10))}
                    options={PRIZE_TYPES.map((type) => ({ value: type.value, label: t(`campaignBuilder.prizes.types.${type.key}`) }))}
                  />
                </div>
                <Textarea
                  label={t('campaignBuilder.prizes.descriptionLabel')}
                  rows={2}
                  value={prize.description}
                  onChange={(e) => onUpdate(prize.key, 'description', e.target.value)}
                />
                {/* Image by upload, full width (components.md §23.6); no URL field. */}
                <ImageUpload
                  id={`prize-${prize.key}-image`}
                  label={t('campaignBuilder.prizes.image')}
                  hint={t('campaignBuilder.prizes.imageHint')}
                  aspect="square"
                  value={prize.image}
                  onChange={(value) => onImageChange(prize.key, value)}
                  onUploadingChange={onUploadingChange}
                />
                <div className="grid gap-4 @xl/form:grid-cols-2">
                  <Input
                    label={t('campaignBuilder.prizes.couponCode')}
                    className="font-mono"
                    value={prize.couponCode}
                    onChange={(e) => onUpdate(prize.key, 'couponCode', e.target.value)}
                  />
                  <Input
                    type="number"
                    className="tabular-nums"
                    label={t('campaignBuilder.prizes.sortOrder')}
                    value={prize.sortOrder}
                    onChange={(e) => onUpdate(prize.key, 'sortOrder', parseInt(e.target.value, 10) || 0)}
                  />
                </div>
              </div>
            </fieldset>
          </li>
        );
      })}
    </ol>
  );
};

export default PrizesStep;
