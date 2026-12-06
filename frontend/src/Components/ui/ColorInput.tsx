import { useEffect, useState, type ReactNode } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCircleCheck, faRotateLeft, faTriangleExclamation } from '@fortawesome/free-solid-svg-icons';
import {
  checkBackgroundColor,
  checkPrimaryColor,
  contrastRatio,
  type CampaignTone,
} from '../campaignTheme';
import { cn, describedBy, focusRing } from './cn';
import { FieldError, FieldLabel, controlClasses, useFieldIds } from './Field';

export { contrastRatio };

const HEX_PATTERN = /^#[0-9A-Fa-f]{6}$/;
/** Value handed to the native picker while the field is empty ("brand default" = page background). */
const EMPTY_PICKER_VALUE = '#120b1f';

/** What the contrast feedback line reports (components.md §15, tokens.md §8). */
export type ColorContrastFeedback =
  | { kind: 'fill'; ratio: number; accepted: boolean }
  | { kind: 'background'; tone: CampaignTone; ratio: number; accepted: boolean };

export type ColorContrastMode = 'fill' | 'background';

const formatRatio = (ratio: number): string => ratio.toFixed(2).replace('.', ',');

/** Default (pt-BR) feedback text; the builder passes the translated one. */
const defaultDescribe = (feedback: ColorContrastFeedback): string => {
  const ratio = formatRatio(feedback.ratio);
  if (feedback.kind === 'fill') {
    return feedback.accepted
      ? `Contraste com o texto do botão: ${ratio}:1`
      : `Contraste baixo (${ratio}:1). A página usa a cor padrão.`;
  }
  if (!feedback.accepted) return `Contraste insuficiente (${ratio}:1). A página usa o fundo padrão da marca.`;
  return feedback.tone === 'light' ? 'Fundo claro: texto escuro' : 'Fundo escuro: texto claro';
};

export interface ColorInputProps {
  id?: string;
  label: ReactNode;
  /** Current color, #RRGGBB (or '' when `emptyLabel` is set). */
  value: string;
  onChange: (value: string) => void;
  /** Screen-reader label of the native picker ("Escolher cor primária no seletor"). */
  pickerLabel?: string;
  /**
   * Contrast feedback: `fill` = color under the button text (white or ink, the best one);
   * `background` = page background (light or dark neutral set). `null` hides the feedback.
   */
  contrastMode?: ColorContrastMode | null;
  /** Feedback text (translated by the caller). */
  describeContrast?: (feedback: ColorContrastFeedback) => ReactNode;
  /** When set, an empty value is valid and means "brand default"; shown as the placeholder. */
  emptyLabel?: string;
  /** Label of the button that clears the color back to the brand default (needs `emptyLabel`). */
  resetLabel?: string;
  invalidMessage?: ReactNode;
  /** Extra static hint below the field (e.g. "Aparece enquanto a imagem de fundo carrega."). */
  hint?: ReactNode;
  disabled?: boolean;
  required?: boolean;
  className?: string;
}

/** Native color picker + editable hex field, with live contrast feedback (components.md §15). */
export const ColorInput = ({
  id,
  label,
  value,
  onChange,
  pickerLabel = 'Escolher cor no seletor',
  contrastMode = 'fill',
  describeContrast = defaultDescribe,
  emptyLabel,
  resetLabel,
  invalidMessage = 'Use o formato #RRGGBB.',
  hint,
  disabled,
  required,
  className,
}: ColorInputProps) => {
  const [text, setText] = useState(value);
  useEffect(() => setText(value), [value]);

  const allowEmpty = emptyLabel !== undefined;
  const isEmpty = text.trim() === '';
  const isHex = HEX_PATTERN.test(text);
  const isValid = isHex || (allowEmpty && isEmpty);

  let feedback: ColorContrastFeedback | null = null;
  if (isHex && contrastMode === 'fill') {
    const check = checkPrimaryColor(text);
    if (check) feedback = { kind: 'fill', ratio: check.ratio, accepted: check.accepted };
  } else if (isHex && contrastMode === 'background') {
    const check = checkBackgroundColor(text);
    if (check) feedback = { kind: 'background', tone: check.tone, ratio: check.ratio, accepted: check.accepted };
  }

  const ids = useFieldIds(id, feedback ? 'contrast' : null, isValid ? null : invalidMessage);
  const swatchColor = isHex ? text : HEX_PATTERN.test(value) ? value : null;
  const noteId = hint ? `${ids.id}-note` : undefined;

  const handleText = (next: string) => {
    setText(next);
    if (HEX_PATTERN.test(next)) onChange(next.toLowerCase());
    else if (allowEmpty && next.trim() === '') onChange('');
  };

  return (
    <div className={cn('flex min-w-0 flex-col gap-1.5', disabled && 'opacity-50 pointer-events-none', className)}>
      <FieldLabel htmlFor={ids.id} required={required}>
        {label}
      </FieldLabel>
      <div className="flex min-w-0">
        <label className="relative inline-flex size-11 shrink-0 cursor-pointer items-center justify-center rounded-l-md border border-r-0 border-input bg-background has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-ring">
          <span className="sr-only">{pickerLabel}</span>
          <input
            type="color"
            value={swatchColor ?? EMPTY_PICKER_VALUE}
            disabled={disabled}
            onChange={(event) => handleText(event.target.value)}
            className="absolute inset-0 size-full cursor-pointer opacity-0"
          />
          <span
            aria-hidden="true"
            className={cn('size-6 rounded-sm ring-1 ring-foreground/20', !swatchColor && 'bg-brand-gradient')}
            style={swatchColor ? { backgroundColor: swatchColor } : undefined}
          />
        </label>
        <input
          id={ids.id}
          type="text"
          inputMode="text"
          spellCheck={false}
          value={text}
          disabled={disabled}
          required={required}
          placeholder={emptyLabel}
          pattern={allowEmpty ? '(#[0-9A-Fa-f]{6})?' : '#[0-9A-Fa-f]{6}'}
          aria-invalid={!isValid || undefined}
          aria-describedby={describedBy(noteId, ids.hintId, ids.errorId)}
          onChange={(event) => handleText(event.target.value)}
          className={cn(
            controlClasses,
            'rounded-l-none font-mono uppercase placeholder:font-sans placeholder:normal-case',
          )}
        />
      </div>
      {hint && (
        <p id={noteId} className="text-sm text-muted-foreground">
          {hint}
        </p>
      )}
      {feedback && (
        <p
          id={ids.hintId}
          className={cn('flex items-center gap-1.5 text-sm', feedback.accepted ? 'text-success' : 'text-warning')}
        >
          <FontAwesomeIcon icon={feedback.accepted ? faCircleCheck : faTriangleExclamation} aria-hidden="true" />
          {describeContrast(feedback)}
        </p>
      )}
      {allowEmpty && resetLabel && !isEmpty && (
        <button
          type="button"
          onClick={() => handleText('')}
          className={cn(
            'inline-flex min-h-11 w-fit items-center gap-2 rounded-md px-2 text-sm font-semibold text-link underline underline-offset-2 hover:text-link-hover',
            focusRing,
          )}
        >
          <FontAwesomeIcon icon={faRotateLeft} aria-hidden="true" />
          {resetLabel}
        </button>
      )}
      <FieldError id={ids.errorId}>{isValid ? null : invalidMessage}</FieldError>
    </div>
  );
};

export default ColorInput;
