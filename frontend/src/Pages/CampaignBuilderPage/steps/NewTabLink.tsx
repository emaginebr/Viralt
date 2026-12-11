import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faArrowUpRightFromSquare } from '@fortawesome/free-solid-svg-icons';
import { buttonClasses, cn, textLinkClasses, type ButtonSize, type ButtonVariant } from '../../../Components/ui';

export interface NewTabLinkProps {
  href: string;
  children: ReactNode;
  /** Icon before the text (decorative). */
  icon?: ReactNode;
  /** Without it, a text link; with it, the link looks like a button of this variant. */
  variant?: ButtonVariant;
  size?: ButtonSize;
  className?: string;
  title?: string;
}

/**
 * Link opened in a new tab from the builder (brands.md §5.4): the form stays in memory in this
 * tab. Always with the ↗ icon and "(abre em nova aba)" for screen readers.
 */
export const NewTabLink = ({ href, children, icon, variant, size = 'sm', className, title }: NewTabLinkProps) => {
  const { t } = useTranslation();
  return (
    <a
      href={href}
      target="_blank"
      rel="noopener noreferrer"
      title={title}
      className={variant
        ? buttonClasses({ variant, size, className: cn('min-h-11', className) })
        : cn(textLinkClasses, 'gap-1.5', className)}
    >
      {icon}
      <span className="min-w-0">{children}</span>
      <FontAwesomeIcon icon={faArrowUpRightFromSquare} className="text-xs" aria-hidden="true" />
      <span className="sr-only"> {t('campaignBuilder.entries.fields.opensNewTab')}</span>
    </a>
  );
};

export default NewTabLink;
