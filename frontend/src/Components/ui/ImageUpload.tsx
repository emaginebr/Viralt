import {
  createContext, useCallback, useContext, useEffect, useRef, useState, type ChangeEvent, type DragEvent, type ReactNode,
} from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faArrowDown, faArrowUpFromBracket, faArrowsRotate, faImage, faTrashCan, faTriangleExclamation, faXmark,
} from '@fortawesome/free-solid-svg-icons';
import { cn, describedBy } from './cn';
import { Alert } from './Alert';
import { Button } from './Button';
import { Spinner } from './Spinner';
import { IMAGE_ACCEPT, ImageUploadError, uploadCampaignImage, validateImageFile } from '../../Services/imageService';
import { isLegacyImageLink, resolveImageSrc } from '../../Services/imageUrl';
import type { CampaignImageUpload, ImageUploadOptions, ImageValue } from '../../types/image';

export type ImageUploadAspect = 'logo' | 'cover' | 'background' | 'square';

export interface ImageUploadProps {
  /** Id of the file input (the other ids derive from it: `-label`, `-hint`, `-error`). */
  id: string;
  /** Field name ("Logo"): accessible name of the input and of the actions. */
  label: string;
  /** Formats, limit and recommended size (always visible, before any error). */
  hint?: ReactNode;
  value: ImageValue | null;
  onChange: (value: CampaignImageUpload | null) => void;
  /** `true` when an upload starts, `false` when it ends by any path (success, error, cancel). */
  onUploadingChange?: (uploading: boolean) => void;
  aspect?: ImageUploadAspect;
  disabled?: boolean;
  className?: string;
  /** Upload function (default: `POST api/Image/campaign`). */
  upload?: (file: File, options: ImageUploadOptions) => Promise<CampaignImageUpload>;
}

interface AspectConfig {
  /** Height of the empty drop zone */
  zone: string;
  /** Thumbnail frame (size + backdrop) */
  frame: string;
  /** Thumbnail fit */
  img: string;
}

/** Proportion by use (docs/design/components.md §23.3). */
const ASPECTS: Record<ImageUploadAspect, AspectConfig> = {
  logo: { zone: 'min-h-28', frame: 'h-16 w-32 bg-transparency-grid', img: 'object-contain p-1' },
  cover: { zone: 'min-h-36 @sm:aspect-video', frame: 'aspect-video w-full @sm:w-40 bg-muted', img: 'object-cover' },
  background: { zone: 'min-h-36', frame: 'aspect-[3/2] w-full @sm:w-36 bg-muted', img: 'object-cover' },
  square: { zone: 'min-h-28', frame: 'size-24 bg-transparency-grid', img: 'object-cover' },
};

const FRAME_BASE = 'relative shrink-0 overflow-hidden rounded-md ring-1 ring-border';
const CARD_BASE = 'flex flex-col gap-3 rounded-lg border p-3 transition-colors duration-150 @sm:flex-row @sm:items-center';

interface UploadingState {
  name: string;
  /** Local preview (`URL.createObjectURL`), revoked when the upload ends */
  preview: string | null;
  /** 0–100, or `null` while the total size is unknown (indeterminate bar) */
  progress: number | null;
}

interface ErrorState {
  message: string;
  /** File to send again with "Tentar de novo" (network/server errors only) */
  retryFile: File | null;
}

/**
 * Feature 016: brand of the images uploaded below this provider (builder: the chosen brand; brand
 * form: the edited brand). Sent as the `brandId` form field, so a team member with write permission
 * stores the image in the brand owner's folder. `null` = the user's own folder.
 */
const ImageUploadBrandContext = createContext<number | null>(null);

export const ImageUploadBrandProvider = ImageUploadBrandContext.Provider;

const createPreview = (file: File): string | null =>
  typeof URL !== 'undefined' && typeof URL.createObjectURL === 'function' ? URL.createObjectURL(file) : null;

const revokePreview = (preview: string | null): void => {
  if (preview && typeof URL !== 'undefined' && typeof URL.revokeObjectURL === 'function') URL.revokeObjectURL(preview);
};

/**
 * Single image field of the campaign builder (docs/design/components.md §23): logo, cover,
 * background and prize image. Same drop zone as `FileInput` (§16), with a visually hidden, focusable
 * `<input type="file">`. States: empty, dragging, uploading (progress + cancel), with image
 * (thumbnail, "Trocar", "Remover") and error (Alert, previous value kept). There is no URL field: a
 * legacy link is shown as the current image.
 *
 * An upload keeps running if the field unmounts (e.g. the builder step changes): the result is still
 * delivered to `onChange` and `onUploadingChange(false)` is called when the request ends, so the
 * builder's pending-upload counter stays correct.
 */
export const ImageUpload = ({
  id,
  label,
  hint,
  value,
  onChange,
  onUploadingChange,
  aspect = 'square',
  disabled = false,
  className,
  upload = uploadCampaignImage,
}: ImageUploadProps) => {
  const { t, i18n } = useTranslation();
  const uploadBrandId = useContext(ImageUploadBrandContext);
  const config = ASPECTS[aspect];
  const labelId = `${id}-label`;
  const hintId = `${id}-hint`;
  const errorId = `${id}-error`;

  const [uploading, setUploading] = useState<UploadingState | null>(null);
  const [error, setError] = useState<ErrorState | null>(null);
  const [dragging, setDragging] = useState(false);
  const [announcement, setAnnouncement] = useState('');
  /** Original name of the file uploaded in this session, by key ("Enviada agora"). */
  const [uploadedName, setUploadedName] = useState<{ key: string; name: string } | null>(null);
  const [thumbFailed, setThumbFailed] = useState(false);

  const inputRef = useRef<HTMLInputElement | null>(null);
  const replaceRef = useRef<HTMLButtonElement | null>(null);
  const abortRef = useRef<AbortController | null>(null);
  const mountedRef = useRef(true);
  const pendingFocusRef = useRef<'replace' | 'input' | null>(null);
  // Latest props, read by the upload callbacks (they may settle after a re-render or an unmount).
  const onChangeRef = useRef(onChange);
  const onUploadingChangeRef = useRef(onUploadingChange);
  const valueRef = useRef(value);
  onChangeRef.current = onChange;
  onUploadingChangeRef.current = onUploadingChange;
  valueRef.current = value;

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
    };
  }, []);

  const thumbSrc = value ? resolveImageSrc(value.url, value.key) : null;
  useEffect(() => setThumbFailed(false), [thumbSrc]);

  // Focus after a state change (§23.5): success → "Trocar"; cancel/remove → the input (drop zone).
  useEffect(() => {
    if (!pendingFocusRef.current || uploading) return;
    const target = pendingFocusRef.current === 'replace' ? (replaceRef.current ?? inputRef.current) : inputRef.current;
    pendingFocusRef.current = null;
    target?.focus();
  });

  const formatMb = (bytes: number): string =>
    (bytes / (1024 * 1024)).toLocaleString(i18n?.language || 'pt', { maximumFractionDigits: 1 });

  /** Translated reason of a failure, and whether "Tentar de novo" makes sense. */
  const describeError = (err: unknown): { reason: string; retryable: boolean } => {
    if (err instanceof ImageUploadError) {
      switch (err.code) {
        case 'type':
          return { reason: t('imageUpload.errorType'), retryable: false };
        case 'size':
          return { reason: t('imageUpload.errorSize', { size: formatMb(err.size ?? 0) }), retryable: false };
        case 'multiple':
          return { reason: t('imageUpload.errorMultiple'), retryable: false };
        case 'unauthorized':
          return { reason: t('imageUpload.errorSession'), retryable: false };
        case 'server':
          return err.message
            ? { reason: t('imageUpload.errorServer', { message: err.message }), retryable: err.status >= 500 }
            : { reason: t('imageUpload.errorNetwork'), retryable: true };
        default:
          break;
      }
    }
    return { reason: t('imageUpload.errorNetwork'), retryable: true };
  };

  const fail = (err: unknown, file: File | null) => {
    const { reason, retryable } = describeError(err);
    const message = valueRef.current ? `${reason} ${t('imageUpload.errorKeptPrevious')}` : reason;
    setError({ message, retryFile: retryable ? file : null });
    setAnnouncement(t('imageUpload.announceError', { label, reason }));
  };

  const startUpload = (file: File) => {
    if (disabled || abortRef.current) return;
    const invalid = validateImageFile(file);
    if (invalid) {
      fail(invalid, null);
      return;
    }

    setError(null);
    const controller = new AbortController();
    abortRef.current = controller;
    const preview = createPreview(file);
    setUploading({ name: file.name, preview, progress: null });
    onUploadingChangeRef.current?.(true);
    setAnnouncement(t('imageUpload.announceStart', { file: file.name }));

    const onProgress = (percent: number) => {
      if (mountedRef.current) setUploading((prev) => (prev ? { ...prev, progress: percent } : prev));
    };

    upload(file, { onProgress, signal: controller.signal, ...(uploadBrandId ? { brandId: uploadBrandId } : {}) })
      .then((result) => {
        onChangeRef.current({ key: result.key, url: result.url });
        if (!mountedRef.current) return;
        setUploadedName({ key: result.key, name: file.name });
        setAnnouncement(t('imageUpload.announceSuccess', { label }));
        pendingFocusRef.current = 'replace';
      })
      .catch((err: unknown) => {
        if (!mountedRef.current) return;
        if (controller.signal.aborted || (err instanceof ImageUploadError && err.code === 'aborted')) {
          setAnnouncement(t('imageUpload.announceCancel', { label }));
          pendingFocusRef.current = valueRef.current ? 'replace' : 'input';
          return;
        }
        fail(err, file);
      })
      .finally(() => {
        revokePreview(preview);
        abortRef.current = null;
        onUploadingChangeRef.current?.(false);
        if (mountedRef.current) setUploading(null);
      });
  };

  const handleFiles = (files: FileList | null) => {
    if (!files || files.length === 0) return;
    if (files.length > 1) {
      fail(new ImageUploadError('multiple'), null);
      return;
    }
    startUpload(files[0]);
  };

  const handleInputChange = (event: ChangeEvent<HTMLInputElement>) => {
    handleFiles(event.target.files);
    // Lets the same file be chosen again after an error or a removal.
    event.target.value = '';
  };

  const cancel = useCallback(() => abortRef.current?.abort(), []);

  const remove = () => {
    onChange(null);
    setUploadedName(null);
    setError(null);
    setAnnouncement(t('imageUpload.announceRemoved', { label }));
    pendingFocusRef.current = 'input';
  };

  const retry = () => {
    if (error?.retryFile) startUpload(error.retryFile);
  };

  const canDrop = !disabled && !uploading;
  const dragProps = canDrop
    ? {
        onDragOver: (event: DragEvent<HTMLElement>) => {
          event.preventDefault();
          setDragging(true);
        },
        onDragLeave: (event: DragEvent<HTMLElement>) => {
          const next = event.relatedTarget as Node | null;
          if (!next || !event.currentTarget.contains(next)) setDragging(false);
        },
        onDrop: (event: DragEvent<HTMLElement>) => {
          event.preventDefault();
          setDragging(false);
          handleFiles(event.dataTransfer?.files ?? null);
        },
      }
    : {};

  const input = (
    <input
      ref={inputRef}
      id={id}
      type="file"
      accept={IMAGE_ACCEPT}
      className="sr-only"
      aria-labelledby={labelId}
      aria-describedby={describedBy(hint ? hintId : null, error ? errorId : null)}
      aria-invalid={error ? true : undefined}
      // With an image (or during the upload) the focus goes to the buttons: no double stop.
      tabIndex={value || uploading ? -1 : undefined}
      disabled={disabled || !!uploading}
      onChange={handleInputChange}
    />
  );

  const renderEmpty = () => (
    <label
      htmlFor={id}
      data-dragging={dragging || undefined}
      {...dragProps}
      className={cn(
        'group flex cursor-pointer flex-col items-center justify-center gap-2 rounded-lg border-2 p-5 text-center',
        'transition-colors duration-150 hover:border-primary hover:bg-primary-subtle',
        'has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-ring',
        dragging ? 'border-solid border-primary bg-primary-subtle' : 'border-dashed border-input bg-background',
        config.zone,
      )}
    >
      <FontAwesomeIcon icon={dragging ? faArrowDown : faImage} aria-hidden="true" className="text-2xl text-muted-foreground" />
      {dragging ? (
        <span className="text-sm font-semibold text-foreground">{t('imageUpload.dropToUpload')}</span>
      ) : (
        <>
          <span className="inline-flex min-h-11 items-center gap-2 rounded-md border border-input bg-surface px-4 text-sm font-semibold text-foreground group-hover:border-primary">
            <FontAwesomeIcon icon={faArrowUpFromBracket} aria-hidden="true" />
            {t('imageUpload.choose')}
          </span>
          <span className="text-sm text-muted-foreground">{t('imageUpload.orDrag')}</span>
        </>
      )}
      {input}
    </label>
  );

  const renderUploading = (state: UploadingState) => {
    const { progress } = state;
    return (
      <div className={cn(CARD_BASE, 'border-border bg-surface-2')}>
        <div className={cn(FRAME_BASE, config.frame)}>
          {state.preview && <img src={state.preview} alt="" className={cn('size-full', config.img)} />}
          <div className="absolute inset-0 flex items-center justify-center bg-surface-2/70 text-foreground">
            <Spinner size="md" decorative />
          </div>
        </div>
        <div className="flex min-w-0 flex-1 flex-col gap-2">
          <p className="truncate text-sm font-semibold text-foreground" title={state.name}>{state.name}</p>
          <p className="text-sm tabular-nums text-muted-foreground">
            {progress === null
              ? t('imageUpload.uploadingIndeterminate')
              : t('imageUpload.uploading', { percent: progress })}
          </p>
          <div
            role="progressbar"
            aria-labelledby={labelId}
            aria-valuemin={0}
            aria-valuemax={100}
            aria-valuenow={progress ?? undefined}
            aria-valuetext={progress === null ? undefined : `${progress}%`}
            className="h-2 w-full overflow-hidden rounded-full bg-muted"
          >
            <div
              className={cn(
                'h-full origin-left rounded-full bg-brand-gradient transition-transform duration-150',
                progress === null && 'motion-safe:animate-pulse',
              )}
              style={{ transform: `scaleX(${progress === null ? 1 : progress / 100})` }}
            />
          </div>
        </div>
        <Button
          variant="outline"
          size="sm"
          className="@sm:shrink-0"
          onClick={cancel}
          aria-label={t('imageUpload.cancelLabel', { label })}
          leftIcon={<FontAwesomeIcon icon={faXmark} aria-hidden="true" />}
        >
          {t('imageUpload.cancel')}
        </Button>
      </div>
    );
  };

  const renderValue = (current: ImageValue) => {
    const legacy = isLegacyImageLink(current.key);
    const uploadedNow = uploadedName && uploadedName.key === current.key ? uploadedName.name : null;
    const justUploaded = uploadedNow !== null;
    const name = uploadedNow ?? t('imageUpload.current');
    const broken = thumbFailed || !thumbSrc;
    const meta = broken
      ? t('imageUpload.loadFailed')
      : legacy
        ? t('imageUpload.legacy')
        : justUploaded
          ? t('imageUpload.justUploaded')
          : t('imageUpload.saved');

    return (
      <div
        data-dragging={dragging || undefined}
        {...dragProps}
        className={cn(CARD_BASE, dragging ? 'border-primary bg-primary-subtle' : 'border-border bg-surface-2')}
      >
        <div className={cn(FRAME_BASE, config.frame)}>
          {broken ? (
            <div className="flex size-full items-center justify-center bg-muted">
              <FontAwesomeIcon icon={faTriangleExclamation} aria-hidden="true" className="text-xl text-warning" />
            </div>
          ) : (
            <img
              src={thumbSrc ?? undefined}
              alt={t('imageUpload.thumbAlt', { label })}
              className={cn('size-full', config.img)}
              onError={() => setThumbFailed(true)}
            />
          )}
        </div>
        <div className="min-w-0 flex-1">
          <p className="truncate text-sm font-semibold text-foreground" title={name}>{name}</p>
          <p className="text-sm text-muted-foreground">
            {dragging ? <span className="font-semibold text-foreground">{t('imageUpload.dropToReplace')}</span> : meta}
          </p>
        </div>
        <div className="grid grid-cols-2 gap-2 @sm:flex @sm:shrink-0">
          <Button
            ref={replaceRef}
            variant="outline"
            size="sm"
            disabled={disabled}
            onClick={() => inputRef.current?.click()}
            aria-label={t('imageUpload.replaceLabel', { label })}
            leftIcon={<FontAwesomeIcon icon={faArrowsRotate} aria-hidden="true" />}
          >
            {t('imageUpload.replace')}
          </Button>
          <Button
            variant="ghost"
            size="sm"
            disabled={disabled}
            onClick={remove}
            aria-label={t('imageUpload.removeLabel', { label })}
            leftIcon={<FontAwesomeIcon icon={faTrashCan} aria-hidden="true" />}
          >
            {t('imageUpload.remove')}
          </Button>
        </div>
      </div>
    );
  };

  return (
    <div
      className={cn('@container flex min-w-0 flex-col gap-1.5', disabled && 'pointer-events-none opacity-50', className)}
      aria-busy={uploading ? true : undefined}
    >
      <span id={labelId} className="text-sm font-semibold text-foreground">{label}</span>
      {uploading ? renderUploading(uploading) : value ? renderValue(value) : renderEmpty()}
      {(uploading || value) && input}
      {hint && <p id={hintId} className="text-sm text-muted-foreground">{hint}</p>}
      {error && (
        <Alert
          id={errorId}
          variant="danger"
          announce={false}
          dismissible
          dismissLabel={t('shared.dismissAlert')}
          onDismiss={() => setError(null)}
          action={error.retryFile ? (
            <Button variant="outline" size="sm" onClick={retry}>{t('imageUpload.retry')}</Button>
          ) : undefined}
        >
          {error.message}
        </Alert>
      )}
      <p className="sr-only" aria-live="polite">{announcement}</p>
    </div>
  );
};

export default ImageUpload;
