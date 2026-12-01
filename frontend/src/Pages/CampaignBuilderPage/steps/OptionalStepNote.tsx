import type { ReactNode } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCircleInfo } from '@fortawesome/free-solid-svg-icons';

/** "Passo opcional…" line at the top of the optional steps (docs/design/entry-methods.md §5). */
const OptionalStepNote = ({ children }: { children: ReactNode }) => (
  <p className="flex items-start gap-2 text-sm text-muted-foreground">
    <FontAwesomeIcon icon={faCircleInfo} className="mt-0.5" aria-hidden="true" />
    <span>{children}</span>
  </p>
);

export default OptionalStepNote;
