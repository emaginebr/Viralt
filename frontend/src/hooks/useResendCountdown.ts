import { useCallback, useEffect, useRef, useState } from 'react';
import type { TFunction } from 'i18next';

/** Wait after a link is sent before another can be asked (contracts/api.md: 1 per minute). */
export const RESEND_WAIT_SECONDS = 60;

/** Marks announced during a short wait (components.md §34.2): 30 and 10 seconds. */
const ANNOUNCE_MARKS = [30, 10] as const;

export interface ResendCountdownOptions {
  /** Called at 30 and 10 s of a wait of up to 60 s (polite announcement), with the seconds left. */
  onWait?: (secondsLeft: number) => void;
  /** Called when the wait is over (polite "Você já pode reenviar…"). */
  onReady?: () => void;
}

export interface ResendCountdown {
  /** Seconds left (0 = can resend) */
  remaining: number;
  waiting: boolean;
  /** Starts (or restarts) a wait of `seconds`. */
  start: (seconds: number) => void;
}

/**
 * Countdown of the "Reenviar link" buttons (components.md §34.2 and §35.3). The visible number is
 * NOT a live region: only the marks (30 s, 10 s) and the release are announced, through the
 * callbacks. A long wait (the 5/hour limit) announces only the release. Based on the end instant,
 * so a throttled background tab still ends on time.
 */
export const useResendCountdown = ({ onWait, onReady }: ResendCountdownOptions = {}): ResendCountdown => {
  const [remaining, setRemaining] = useState(0);
  const endRef = useRef(0);
  const lastRef = useRef(0);
  const longRef = useRef(false);
  const timerRef = useRef<number | null>(null);
  const callbacks = useRef<ResendCountdownOptions>({ onWait, onReady });
  callbacks.current = { onWait, onReady };

  const stop = useCallback(() => {
    if (timerRef.current !== null) {
      window.clearInterval(timerRef.current);
      timerRef.current = null;
    }
  }, []);

  useEffect(() => stop, [stop]);

  const start = useCallback((seconds: number) => {
    const total = Math.max(1, Math.ceil(Number.isFinite(seconds) ? seconds : RESEND_WAIT_SECONDS));
    stop();
    endRef.current = Date.now() + total * 1000;
    lastRef.current = total;
    longRef.current = total > RESEND_WAIT_SECONDS;
    setRemaining(total);
    timerRef.current = window.setInterval(() => {
      const left = Math.max(0, Math.ceil((endRef.current - Date.now()) / 1000));
      const previous = lastRef.current;
      if (left === previous) return;
      lastRef.current = left;
      setRemaining(left);
      if (left === 0) {
        stop();
        callbacks.current.onReady?.();
        return;
      }
      if (!longRef.current && ANNOUNCE_MARKS.some((mark) => previous > mark && left <= mark)) {
        callbacks.current.onWait?.(left);
      }
    }, 1000);
  }, [stop]);

  return { remaining, waiting: remaining > 0, start };
};

/**
 * Wait as words (`{{time}}` of `CONFIRMATION_RATE_LIMITED`): under a minute "N segundos", otherwise
 * minutes rounded up ("1 minuto", "N minutos"), components.md §35.3.
 */
export const formatWait = (t: TFunction, seconds: number): string => {
  const value = Math.max(1, Math.ceil(seconds));
  if (value < 60) return t('auth.time.seconds', { count: value });
  return t('auth.time.minutes', { count: Math.ceil(value / 60) });
};

export default useResendCountdown;
