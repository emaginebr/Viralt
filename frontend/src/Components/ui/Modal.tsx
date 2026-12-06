import type { ReactNode, RefObject } from 'react';
import * as DialogPrimitive from '@radix-ui/react-dialog';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faXmark } from '@fortawesome/free-solid-svg-icons';
import { cn } from './cn';
import { Button } from './Button';
import { useReturnFocus } from './useReturnFocus';

/** `full`: full-screen sheet (docs/design/entry-methods.md §2.3 and §4.4). */
export type ModalSize = 'sm' | 'md' | 'lg' | 'xl' | 'full';

export interface ModalProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /** Required: it is the dialog's accessible name (aria-labelledby). */
  title: ReactNode;
  description?: ReactNode;
  footer?: ReactNode;
  size?: ModalSize;
  /** Element that receives focus when the modal opens (default: first focusable). */
  initialFocus?: RefObject<HTMLElement>;
  /** Blocks closing by Esc, overlay and X (e.g. while a request is running). */
  preventClose?: boolean;
  closeLabel?: string;
  /** Optional trigger; when given, Radix returns focus to it on close. */
  trigger?: ReactNode;
  /**
   * Runs before the focus returns to the opener. Calling `event.preventDefault()` keeps the
   * focus where the caller put it (e.g. on a field created by the modal's choice).
   */
  onCloseAutoFocus?: (event: Event) => void;
  className?: string;
  children?: ReactNode;
}

const sizeClasses: Record<Exclude<ModalSize, 'full'>, string> = {
  sm: 'max-w-md',
  md: 'max-w-lg',
  lg: 'max-w-2xl',
  xl: 'max-w-4xl',
};

const dialogClasses = cn(
  'fixed inset-x-4 top-1/2 z-50 mx-auto w-auto -translate-y-1/2 max-h-[85dvh] overflow-y-auto',
  'rounded-lg border border-border bg-surface p-6 text-surface-foreground shadow-lg',
  'motion-safe:data-[state=open]:animate-pop-in focus-visible:outline-none',
);

const fullClasses = cn(
  'fixed inset-0 z-50 flex h-dvh max-h-dvh w-full max-w-none flex-col rounded-none bg-background p-0',
  'text-foreground motion-safe:data-[state=open]:animate-fade-in focus-visible:outline-none',
);

/**
 * Modal over Radix Dialog (docs/design/components.md §9): focus trap, Esc, focus return to the
 * trigger, aria-modal and scroll lock come from Radix and must not be disabled (FR-009).
 */
export const Modal = ({
  open,
  onOpenChange,
  title,
  description,
  footer,
  size = 'md',
  initialFocus,
  preventClose = false,
  closeLabel = 'Fechar',
  trigger,
  onCloseAutoFocus,
  className,
  children,
}: ModalProps) => {
  // With a Radix Trigger, Radix itself returns the focus to it.
  const returnFocus = useReturnFocus(!trigger);
  const isFull = size === 'full';

  const handleOpenChange = (next: boolean) => {
    if (!next && preventClose) return;
    onOpenChange(next);
  };

  const closeButton = (
    <DialogPrimitive.Close asChild>
      <Button
        variant="ghost"
        size="icon"
        aria-label={closeLabel}
        disabled={preventClose}
        className={isFull ? 'shrink-0' : 'absolute right-3 top-3'}
      >
        <FontAwesomeIcon icon={faXmark} aria-hidden="true" />
      </Button>
    </DialogPrimitive.Close>
  );

  return (
    <DialogPrimitive.Root open={open} onOpenChange={handleOpenChange}>
      {trigger && <DialogPrimitive.Trigger asChild>{trigger}</DialogPrimitive.Trigger>}
      <DialogPrimitive.Portal>
        <DialogPrimitive.Overlay className="fixed inset-0 z-50 bg-overlay/70 motion-safe:data-[state=open]:animate-fade-in" />
        <DialogPrimitive.Content
          {...(description ? {} : { 'aria-describedby': undefined })}
          onCloseAutoFocus={(event) => {
            onCloseAutoFocus?.(event);
            if (event.defaultPrevented) return;
            returnFocus.onCloseAutoFocus(event);
          }}
          onOpenAutoFocus={(event) => {
            returnFocus.rememberOpener();
            if (initialFocus?.current) {
              event.preventDefault();
              initialFocus.current.focus();
            }
          }}
          className={cn(isFull ? fullClasses : [dialogClasses, sizeClasses[size as Exclude<ModalSize, 'full'>]], className)}
        >
          {isFull ? (
            <>
              <div className="sticky top-0 z-10 flex items-center gap-2 border-b border-border bg-surface px-4 py-3">
                <div className="min-w-0 flex-1">
                  <DialogPrimitive.Title className="font-display text-lg font-bold">{title}</DialogPrimitive.Title>
                  {description && (
                    <DialogPrimitive.Description className="text-sm text-muted-foreground">
                      {description}
                    </DialogPrimitive.Description>
                  )}
                </div>
                {closeButton}
              </div>
              {children !== undefined && <div className="flex-1 overflow-y-auto px-4 py-4">{children}</div>}
              {footer && (
                <div className="flex flex-col-reverse gap-2 border-t border-border bg-surface px-4 py-3 sm:flex-row sm:justify-end">
                  {footer}
                </div>
              )}
            </>
          ) : (
            <>
              <DialogPrimitive.Title className="font-display text-xl font-semibold pr-12">{title}</DialogPrimitive.Title>
              {description && (
                <DialogPrimitive.Description className="mt-2 text-sm text-muted-foreground">
                  {description}
                </DialogPrimitive.Description>
              )}
              {children !== undefined && <div className="mt-4">{children}</div>}
              {footer && <div className="mt-6 flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">{footer}</div>}
              {closeButton}
            </>
          )}
        </DialogPrimitive.Content>
      </DialogPrimitive.Portal>
    </DialogPrimitive.Root>
  );
};

/** Closes the surrounding Modal (e.g. a "Cancelar" button in the footer). */
export const ModalClose = DialogPrimitive.Close;

export default Modal;
