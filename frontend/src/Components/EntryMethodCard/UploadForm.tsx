import { useEffect, useRef, useState, type ChangeEvent, type FormEvent, type ReactNode, type RefObject } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faCircleExclamation, faCircleXmark, faFilePdf, faPaperPlane, faXmark,
} from '@fortawesome/free-solid-svg-icons';
import { Button, Spinner, cn, controlClasses, describedBy } from '../ui';
import { ApiError } from '../../Services/apiHelpers';
import type { EntryCompletionOutcome, EntryMethodData, EntrySubmissionInput } from '../../types/campaignEntry';
import { messageClasses, submitButtonClasses } from './cardStyles';

/** Types accepted by `submit-entry` (the server checks the file signature again, R4). */
export const SUBMISSION_ACCEPT = 'image/jpeg,image/png,image/webp,image/gif,application/pdf';
export const SUBMISSION_TYPES: ReadonlySet<string> = new Set(SUBMISSION_ACCEPT.split(','));
/** 10 MB, as on the server */
export const SUBMISSION_MAX_BYTES = 10 * 1024 * 1024;
/** Order number limit (purchase, 16) */
export const ORDER_NUMBER_MAX_LENGTH = 100;

/** Extensions accepted when the browser gives no MIME type (some Android pickers). */
const EXTENSION_TYPES: Record<string, string> = {
  jpg: 'image/jpeg', jpeg: 'image/jpeg', png: 'image/png', webp: 'image/webp', gif: 'image/gif', pdf: 'application/pdf',
};

/** MIME type of the chosen file (from the browser or the extension), or '' when unknown. */
export const submissionTypeOf = (file: File): string => {
  if (file.type) return file.type.toLowerCase();
  const extension = file.name.split('.').pop()?.toLowerCase() ?? '';
  return EXTENSION_TYPES[extension] ?? '';
};

/** Local check before sending (components.md §31.3): `INVALID_FILE_TYPE`, `FILE_TOO_LARGE` or null. */
export const checkSubmissionFile = (file: File): 'INVALID_FILE_TYPE' | 'FILE_TOO_LARGE' | null => {
  if (!SUBMISSION_TYPES.has(submissionTypeOf(file))) return 'INVALID_FILE_TYPE';
  if (file.size > SUBMISSION_MAX_BYTES) return 'FILE_TOO_LARGE';
  return null;
};

/** "1,2" MB in the page language (chip and the FILE_TOO_LARGE message). */
export const formatSubmissionSize = (bytes: number, language: string): string => {
  const megabytes = bytes / (1024 * 1024);
  try {
    return new Intl.NumberFormat(language, { minimumFractionDigits: 1, maximumFractionDigits: 1 }).format(megabytes);
  } catch {
    return megabytes.toFixed(1);
  }
};

export interface SubmissionFilePickerProps {
  id: string;
  label: ReactNode;
  /** Classes of the `<label>` (default: `text-sm font-semibold text-foreground`) */
  labelClassName?: string;
  hint: ReactNode;
  hintId: string;
  /** Ids read before the hint (rejection note, instructions) */
  describedByBefore?: ReadonlyArray<string | null | undefined>;
  /** Error region of the form (`{id}-msg`), always in the description */
  msgId: string;
  file: File | null;
  invalid: boolean;
  /** While sending the field is hidden (not removed): the chosen file is kept for a retry */
  sending: boolean;
  preview: boolean;
  inputRef: RefObject<HTMLInputElement>;
  onChoose: (file: File | null) => void;
  onRemove: () => void;
}

/**
 * Native file field of the submissions (components.md §31.3): focusable, camera/gallery on phones,
 * the chip with the name, the size and the thumbnail of an image (Blob URL revoked when the file
 * changes or the field unmounts). Used by `UploadForm` (upload 5 and manual purchase 16).
 */
export const SubmissionFilePicker = ({
  id, label, labelClassName, hint, hintId, describedByBefore = [], msgId, file, invalid, sending, preview,
  inputRef, onChoose, onRemove,
}: SubmissionFilePickerProps) => {
  const { t, i18n } = useTranslation();
  const [thumbnail, setThumbnail] = useState<string | null>(null);

  // Thumbnail of a chosen image: revoked when the file changes or the field unmounts.
  useEffect(() => {
    if (!file || !submissionTypeOf(file).startsWith('image/') || typeof URL.createObjectURL !== 'function') {
      setThumbnail(null);
      return undefined;
    }
    const url = URL.createObjectURL(file);
    setThumbnail(url);
    return () => { URL.revokeObjectURL(url); };
  }, [file]);

  const isPdf = file ? submissionTypeOf(file) === 'application/pdf' : false;

  return (
    <>
      <label htmlFor={id} className={labelClassName ?? 'text-sm font-semibold text-foreground'}>{label}</label>
      {/* Hidden (not removed) while sending: the chosen file is kept for a retry. */}
      <input
        ref={inputRef}
        id={id}
        type="file"
        accept={SUBMISSION_ACCEPT}
        disabled={preview}
        aria-invalid={invalid || undefined}
        aria-describedby={describedBy(...describedByBefore, hintId, msgId)}
        onChange={(event: ChangeEvent<HTMLInputElement>) => onChoose(event.target.files?.[0] ?? null)}
        className={cn(
          sending ? 'hidden' : 'block',
          'w-full min-w-0 cursor-pointer rounded-md border border-dashed border-input bg-background p-2 text-sm text-foreground',
          'hover:border-foreground/70 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring',
          'aria-[invalid=true]:border-solid aria-[invalid=true]:border-danger aria-[invalid=true]:ring-1 aria-[invalid=true]:ring-danger',
          'file:mr-3 file:min-h-11 file:cursor-pointer file:rounded-md file:border file:border-solid file:border-input',
          'file:bg-surface file:px-4 file:text-sm file:font-semibold file:text-foreground',
        )}
      />
      <p id={hintId} className="text-sm text-muted-foreground">{hint}</p>

      {file && (
        <div className="flex items-center gap-3 rounded-md bg-surface-2 p-2">
          {thumbnail ? (
            <img src={thumbnail} alt="" className="size-12 shrink-0 rounded-md object-cover" />
          ) : (
            <span aria-hidden="true" className="grid size-12 shrink-0 place-items-center rounded-md bg-muted text-xl text-muted-foreground">
              <FontAwesomeIcon icon={isPdf ? faFilePdf : faCircleExclamation} />
            </span>
          )}
          <div className="min-w-0 flex-1">
            <p className="truncate text-sm font-semibold text-foreground">{file.name}</p>
            <p className="text-sm tabular-nums text-muted-foreground">
              {t('entryMethod.upload.size', { size: formatSubmissionSize(file.size, i18n.language) })}
            </p>
          </div>
          {!sending && (
            <Button
              variant="ghost"
              size="icon"
              aria-label={t('entryMethod.upload.removeFile', { name: file.name })}
              onClick={onRemove}
              disabled={preview}
            >
              <FontAwesomeIcon icon={faXmark} aria-hidden="true" />
            </Button>
          )}
        </div>
      )}
    </>
  );
};

export interface UploadFormProps {
  /** `upload` (5) or `purchase` (16, "Comprovante" + optional order number) */
  kind: 'upload' | 'purchase';
  entry: EntryMethodData;
  /** Builder preview: fields disabled, nothing is sent (§31.8). */
  preview: boolean;
  /** Last submission was rejected: the note goes above the form and in the field description. */
  rejection?: { reason: string | null } | null;
  /** Sends the file (`submit-entry`); resolves with the outcome. */
  onSubmit: (submission: EntrySubmissionInput) => void | Promise<void | EntryCompletionOutcome>;
}

/**
 * Form of the "Enviar arquivo" (5) and "Compra manual" (16) cards (components.md §31.3): native
 * file field (focusable, camera/gallery on phones), local type/size check, optional order number,
 * errors in the `assertive` region. The file address never appears on the page.
 */
const UploadForm = ({ kind, entry, preview, rejection = null, onSubmit }: UploadFormProps) => {
  const { t, i18n } = useTranslation();
  const isPurchase = kind === 'purchase';
  const base = `em-${entry.entryMethodId}`;
  const fileId = `${base}-file`;
  const howId = `${base}-how`;
  const hintId = `${base}-hint`;
  const msgId = `${base}-msg`;
  const rejectedId = `${base}-rejected`;
  const orderId = `${base}-order`;

  const [file, setFile] = useState<File | null>(null);
  const [orderNumber, setOrderNumber] = useState('');
  const [sending, setSending] = useState(false);
  const [invalid, setInvalid] = useState(false);
  const [message, setMessage] = useState<string | null>(null);
  const inputRef = useRef<HTMLInputElement>(null);
  const mountedRef = useRef(true);
  /** Bumped to move the focus to the file field after the next render (it is hidden while sending). */
  const [focusTick, setFocusTick] = useState(0);

  useEffect(() => {
    mountedRef.current = true;
    return () => { mountedRef.current = false; };
  }, []);

  useEffect(() => {
    if (focusTick > 0) inputRef.current?.focus();
  }, [focusTick]);

  const instructions = entry.instructions?.trim() || null;
  const orderLabel = isPurchase ? entry.entryLabel?.trim() || null : null;

  const formatSize = (bytes: number): string => formatSubmissionSize(bytes, i18n.language);

  const errorFor = (code: string, chosen: File | null = file): string => {
    if (code === 'FILE_TOO_LARGE' && chosen) {
      return t('entryMethod.errors.FILE_TOO_LARGE_size', { size: formatSize(chosen.size) });
    }
    return t(`entryMethod.errors.${code}`);
  };

  const showError = (text: string) => {
    setInvalid(true);
    setMessage(text);
    setFocusTick((tick) => tick + 1);
  };

  const handleChange = (chosen: File | null) => {
    setFile(chosen);
    setMessage(null);
    setInvalid(false);
    if (!chosen) return;
    const problem = checkSubmissionFile(chosen);
    if (problem) {
      // The chip stays (it shows what was chosen); the field is marked.
      setInvalid(true);
      setMessage(errorFor(problem, chosen));
    }
  };

  const removeFile = () => {
    setFile(null);
    setMessage(null);
    setInvalid(false);
    if (inputRef.current) {
      inputRef.current.value = '';
      inputRef.current.focus();
    }
  };

  const submit = async () => {
    if (preview || sending) return;
    if (!file) {
      showError(t('entryMethod.errors.FILE_REQUIRED'));
      return;
    }
    const problem = checkSubmissionFile(file);
    if (problem) {
      showError(errorFor(problem));
      return;
    }

    // Emptied before the call: the same error is announced again at every attempt.
    setMessage(null);
    setInvalid(false);
    setSending(true);
    let outcome: EntryCompletionOutcome | undefined;
    try {
      outcome = (await onSubmit({ file, orderNumber: isPurchase && orderLabel ? orderNumber : null })) as EntryCompletionOutcome | undefined;
    } catch (err) {
      outcome = err instanceof ApiError && err.status === 429
        ? { ok: false, rateLimited: true }
        : { ok: false, network: true };
    }
    if (!mountedRef.current) return;
    setSending(false);
    if (!outcome || outcome.ok) return;

    if (outcome.rateLimited) {
      showError(t('entryMethod.errors.rateLimited'));
      return;
    }
    if (outcome.network) {
      showError(t('entryMethod.errors.network'));
      return;
    }
    switch (outcome.code) {
      case 'FILE_REQUIRED':
      case 'INVALID_FILE_TYPE':
      case 'FILE_TOO_LARGE':
        showError(t(`entryMethod.errors.${outcome.code}`));
        break;
      default:
        // SUBMISSION_PENDING and the general rules are shown by the page (toast) and the card state.
        break;
    }
  };

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    void submit();
  };

  const resubmit = !!rejection;

  return (
    <form
      noValidate
      onSubmit={handleSubmit}
      aria-label={t(isPurchase ? 'entryMethod.purchase.formLabel' : 'entryMethod.upload.formLabel', { title: entry.title })}
      aria-busy={sending || undefined}
      className="flex flex-col gap-2"
    >
      {rejection && (
        <p id={rejectedId} className="flex items-start gap-2 rounded-md bg-danger-subtle px-3 py-2.5 text-sm text-foreground">
          <FontAwesomeIcon icon={faCircleXmark} className="mt-0.5 text-danger" aria-hidden="true" />
          {/* The reason is plain text typed by the organizer. */}
          <span className="min-w-0 whitespace-pre-line break-words">
            {rejection.reason?.trim()
              ? (
                <>
                  <strong className="font-semibold">{t('entryMethod.state.rejectedLabel')}</strong>{' '}
                  {t('entryMethod.state.rejected', { reason: rejection.reason.trim() })}
                </>
              )
              : (
                <>
                  <strong className="font-semibold">{t('entryMethod.state.rejectedNoReasonLabel')}</strong>{' '}
                  {t('entryMethod.state.rejectedNoReason')}
                </>
              )}
          </span>
        </p>
      )}

      {instructions && (
        <div id={howId} className="flex flex-col gap-1 rounded-md bg-surface-2 px-3 py-2.5">
          <p className="text-xs font-semibold uppercase tracking-wide text-muted-foreground">
            {t(isPurchase ? 'entryMethod.purchase.howTo' : 'entryMethod.upload.howTo')}
          </p>
          <p className="whitespace-pre-line break-words text-sm text-foreground">{instructions}</p>
        </div>
      )}

      <SubmissionFilePicker
        id={fileId}
        label={t(isPurchase ? 'entryMethod.purchase.fileLabel' : 'entryMethod.upload.fileLabel')}
        hint={t('entryMethod.upload.hint')}
        hintId={hintId}
        describedByBefore={[rejection ? rejectedId : null, instructions ? howId : null]}
        msgId={msgId}
        file={file}
        invalid={invalid}
        sending={sending}
        preview={preview}
        inputRef={inputRef}
        onChoose={handleChange}
        onRemove={removeFile}
      />

      {orderLabel && (
        <div className="flex min-w-0 flex-col gap-1.5">
          <label htmlFor={orderId} className="break-words text-sm font-semibold text-foreground">
            {t('entryMethod.purchase.orderOptional', { label: orderLabel })}
          </label>
          <input
            id={orderId}
            type="text"
            maxLength={ORDER_NUMBER_MAX_LENGTH}
            autoComplete="off"
            spellCheck={false}
            value={orderNumber}
            readOnly={sending}
            disabled={preview}
            onChange={(event) => setOrderNumber(event.target.value)}
            className={cn(controlClasses, 'min-h-12 font-mono')}
          />
        </div>
      )}

      <p id={msgId} aria-live="assertive" aria-atomic="true" className={messageClasses('error')}>
        {message && (
          <>
            <FontAwesomeIcon icon={faCircleExclamation} className="mt-0.5" aria-hidden="true" />
            <span>{message}</span>
          </>
        )}
      </p>

      <button
        type="submit"
        aria-disabled={sending || undefined}
        aria-busy={sending || undefined}
        disabled={preview}
        className={submitButtonClasses(sending)}
      >
        {sending ? (
          <>
            <Spinner size="sm" decorative />
            {t('entryMethod.upload.submitting')}
          </>
        ) : (
          <>
            <span>
              {resubmit ? t('entryMethod.upload.resubmit') : t('entryMethod.upload.submit')}
              <span className="sr-only">: {entry.title}</span>
            </span>
            <FontAwesomeIcon icon={faPaperPlane} aria-hidden="true" />
          </>
        )}
      </button>
    </form>
  );
};

export default UploadForm;
