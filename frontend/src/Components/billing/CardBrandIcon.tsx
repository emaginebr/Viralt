import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faCcAmex,
  faCcDinersClub,
  faCcDiscover,
  faCcJcb,
  faCcMastercard,
  faCcVisa,
} from '@fortawesome/free-brands-svg-icons';
import { faCreditCard, type IconDefinition } from '@fortawesome/free-solid-svg-icons';
import type { CardBrand } from '../../Services/paymentRules';
import { cn } from '../ui';

const ICONS: Partial<Record<CardBrand, IconDefinition>> = {
  visa: faCcVisa,
  mastercard: faCcMastercard,
  amex: faCcAmex,
  diners: faCcDinersClub,
  discover: faCcDiscover,
  jcb: faCcJcb,
};

/** Brand icon (docs/design/pricing.md §3.5); Elo/Hipercard/unknown → generic card. Decorative. */
export const CardBrandIcon = ({ brand, className }: { brand: CardBrand; className?: string }) => (
  <FontAwesomeIcon icon={ICONS[brand] ?? faCreditCard} aria-hidden="true" className={cn('text-muted-foreground', className)} />
);

export default CardBrandIcon;
