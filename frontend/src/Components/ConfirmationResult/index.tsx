import { forwardRef, type ReactNode } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faCircleCheck, faCircleExclamation, faHourglassEnd, faLink, faLinkSlash, type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { Spinner, cn } from '../ui';

/** Outcome of a confirmation link (pages `/c/:slug/confirm-email` and `/account/confirm-email`). */
export type ConfirmationOutcome = 'loading' | 'success' | 'expired' | 'used' | 'invalid' | 'error';

/** `code` of the API → outcome (unknown codes read as an invalid link). */
export const confirmationOutcomeOf = (code: string | null | undefined): ConfirmationOutcome => {
  if (code === 'CONFIRMATION_LINK_EXPIRED') return 'expired';
  if (code === 'CONFIRMATION_LINK_USED') return 'used';
  return 'invalid';
};

const LOOKS: Record<Exclude<ConfirmationOutcome, 'loading'>, { icon: IconDefinition; circle: string }> = {
  success: { icon: faCircleCheck, circle: 'bg-success-subtle text-success' },
  expired: { icon: faHourglassEnd, circle: 'bg-warning-subtle text-warning' },
  used: { icon: faLink, circle: 'bg-muted text-muted-foreground' },
  invalid: { icon: faLinkSlash, circle: 'bg-danger-subtle text-danger' },
  error: { icon: faCircleExclamation, circle: 'bg-danger-subtle text-danger' },
};

export interface ConfirmationResultProps {
  outcome: ConfirmationOutcome;
  /** `role="status"` text while loading */
  loadingText: string;
  title?: string;
  /** Text under the title */
  children?: ReactNode;
  /** Stacked full-width buttons */
  actions?: ReactNode;
}

/**
 * Result block of the confirmation pages (components.md §35.1): icon circle (decorative), `h1` that
 * says the state (focusable, it receives the focus when the loading ends), text and actions.
 */
const ConfirmationResult = forwardRef<HTMLHeadingElement, ConfirmationResultProps>(
  ({ outcome, loadingText, title, children, actions }, ref) => {
    if (outcome === 'loading') {
      return (
        <div className="flex flex-col items-center gap-4 py-6 text-center">
          <Spinner size="lg" decorative className="text-primary" />
          <p role="status" className="text-base text-foreground">{loadingText}</p>
        </div>
      );
    }
    const look = LOOKS[outcome];
    return (
      <div className="flex flex-col items-center gap-4 text-center">
        <span aria-hidden="true" className={cn('grid size-16 place-items-center rounded-full text-3xl', look.circle)}>
          <FontAwesomeIcon icon={look.icon} />
        </span>
        <h1
          ref={ref}
          tabIndex={-1}
          className="font-display text-2xl font-bold focus:outline-none focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
        >
          {title}
        </h1>
        {children && <div className="flex flex-col gap-2 text-base text-foreground">{children}</div>}
        {actions && <div className="flex w-full flex-col gap-2">{actions}</div>}
      </div>
    );
  },
);

ConfirmationResult.displayName = 'ConfirmationResult';

export default ConfirmationResult;
