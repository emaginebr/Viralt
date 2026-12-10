import { useCallback, useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCheck, faCopy } from '@fortawesome/free-solid-svg-icons';
import { Button, type ButtonVariant } from '../../Components/ui';

/** Announces a message in a polite live region; the same text can be announced again. */
export type Announce = (message: string) => void;

/**
 * One polite `sr-only` live region per context (page or modal, design §8). Clears the text and
 * writes it again on the next tick, so repeating "Copiado" is announced every time.
 */
export const useLiveAnnouncer = (): { message: string; announce: Announce } => {
  const [message, setMessage] = useState<string>('');
  const timerRef = useRef<number | undefined>(undefined);

  useEffect(() => () => { window.clearTimeout(timerRef.current); }, []);

  const announce = useCallback<Announce>((next) => {
    setMessage('');
    window.clearTimeout(timerRef.current);
    timerRef.current = window.setTimeout(() => { setMessage(next); }, 30);
  }, []);

  return { message, announce };
};

export interface LiveRegionProps {
  message: string;
}

export const LiveRegion = ({ message }: LiveRegionProps) => (
  <div aria-live="polite" role="status" className="sr-only" data-testid="copy-live-region">
    {message}
  </div>
);

/** Selects the whole content of an element (fallback when the clipboard is not available). */
export const selectContents = (element: HTMLElement | null): void => {
  if (!element) return;
  if (element instanceof HTMLInputElement || element instanceof HTMLTextAreaElement) {
    element.focus();
    element.select();
    return;
  }
  const selection = typeof window.getSelection === 'function' ? window.getSelection() : null;
  if (!selection || typeof document.createRange !== 'function') return;
  const range = document.createRange();
  range.selectNodeContents(element);
  selection.removeAllRanges();
  selection.addRange(range);
};

export interface CopyButtonProps {
  /** Exact text written to the clipboard. */
  text: string;
  /** Contextual accessible name ("Copiar token", "Copiar endereço do servidor"…). */
  ariaLabel: string;
  /** Text announced in the live region on success ("Token copiado."). */
  copiedMessage: string;
  announce: Announce;
  /** Selects the source text when copying fails. */
  onSelectFallback: () => void;
  variant?: ButtonVariant;
}

const COPIED_MS = 2000;

/** "Copiar" button (design §8): icon + text swap to "Copiado" for 2 s, live announcement, fallback selection. */
export const CopyButton = ({
  text,
  ariaLabel,
  copiedMessage,
  announce,
  onSelectFallback,
  variant = 'outline',
}: CopyButtonProps) => {
  const { t } = useTranslation();
  const [copied, setCopied] = useState<boolean>(false);
  const timerRef = useRef<number | undefined>(undefined);

  useEffect(() => () => { window.clearTimeout(timerRef.current); }, []);

  const handleCopy = async (): Promise<void> => {
    try {
      if (!navigator.clipboard || typeof navigator.clipboard.writeText !== 'function') {
        throw new Error('Clipboard unavailable');
      }
      await navigator.clipboard.writeText(text);
      setCopied(true);
      announce(copiedMessage);
      window.clearTimeout(timerRef.current);
      timerRef.current = window.setTimeout(() => { setCopied(false); }, COPIED_MS);
    } catch {
      onSelectFallback();
      const failed = t('access_tokens.copy.failed');
      announce(failed);
      toast.error(failed);
    }
  };

  return (
    <Button
      variant={variant}
      size="sm"
      aria-label={ariaLabel}
      className="min-w-[6.5rem]"
      leftIcon={<FontAwesomeIcon icon={copied ? faCheck : faCopy} aria-hidden="true" />}
      onClick={() => { void handleCopy(); }}
    >
      {copied ? t('access_tokens.copy.done') : t('access_tokens.copy.label')}
    </Button>
  );
};

export default CopyButton;
