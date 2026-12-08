import { useEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faArrowUpRightFromSquare, faCheck, faChevronDown, faChevronUp, faCircleCheck, faCircleExclamation, faCircleXmark,
  faFileArrowUp, faFilePdf, faHourglassHalf, faImage, faInbox, faXmark,
} from '@fortawesome/free-solid-svg-icons';
import { Alert, Badge, Button, Modal, Skeleton, Spinner, Textarea, cn, focusRing, textLinkClasses } from '../../Components/ui';
import { useClient } from '../../hooks/useClient';
import { ApiError, parseUtcDate } from '../../Services/apiHelpers';
import {
  DEFAULT_ENTRY_ACTION_ICON, ENTRY_ACTION_TYPE, entryActionTileStyle, getEntryAction,
} from '../../Services/entryActionCatalog';
import { CLIENT_ENTRY_STATUS, type EntrySubmissionInfo } from '../../types/client';

export type SubmissionFilter = 'pending' | 'approved' | 'rejected' | 'all';

const FILTERS: readonly SubmissionFilter[] = ['pending', 'approved', 'rejected', 'all'];

const FILTER_STATUS: Record<Exclude<SubmissionFilter, 'all'>, number> = {
  pending: CLIENT_ENTRY_STATUS.PENDING,
  approved: CLIENT_ENTRY_STATUS.APPROVED,
  rejected: CLIENT_ENTRY_STATUS.REJECTED,
};

/** Reason limit (server `RejectAsync`, ≤ 300). */
export const REJECT_REASON_MAX_LENGTH = 300;

/** Revoke the PDF Blob URL after the new tab had time to load it. */
const PDF_REVOKE_MS = 60_000;

export interface SubmissionsPanelProps {
  submissions: EntrySubmissionInfo[];
  status: 'loading' | 'ready' | 'failed';
  onRetry: () => void;
  /** Current points of each task (`entryId` → points), for "+N pontos" of a pending submission. */
  taskPoints: ReadonlyMap<number, number>;
  /** A decision was saved: the page updates its list (badge, counters). */
  onUpdate: (clientEntryId: number, patch: Partial<EntrySubmissionInfo>) => void;
  /** The list changed on the server (409): reload it. */
  onReload: () => void;
  /** Polite announcement of the page (`aria-live`). */
  announce: (message: string) => void;
}

const byNewest = (a: EntrySubmissionInfo, b: EntrySubmissionInfo): number => {
  const at = parseUtcDate(a.submittedAt);
  const bt = parseUtcDate(b.submittedAt);
  return (Number.isNaN(bt) ? 0 : bt) - (Number.isNaN(at) ? 0 : at) || b.clientEntryId - a.clientEntryId;
};

const matches = (submission: EntrySubmissionInfo, filter: SubmissionFilter): boolean =>
  filter === 'all' || submission.status === FILTER_STATUS[filter];

const isImage = (submission: EntrySubmissionInfo): boolean => (submission.fileContentType ?? '').startsWith('image/');
const isPdf = (submission: EntrySubmissionInfo): boolean => submission.fileContentType === 'application/pdf';

const approveButtonId = (id: number): string => `sub-${id}-approve`;
const rejectButtonId = (id: number): string => `sub-${id}-reject`;
const PANEL_ID = 'submissions-panel';

/**
 * "Envios" of the participant list (components.md §32): pending counter, status filter, the list
 * of files/proofs with the private viewer (Blob + object URL, revoked on close) and the
 * Approve / Reject decisions. Participant texts (reason, order number) are plain text.
 */
const SubmissionsPanel = ({
  submissions, status, onRetry, taskPoints, onUpdate, onReload, announce,
}: SubmissionsPanelProps) => {
  const { t, i18n } = useTranslation();
  const { approveSubmission, rejectSubmission, getSubmissionFile } = useClient();
  const [filter, setFilter] = useState<SubmissionFilter>('pending');
  /** Decision running: `clientEntryId` and which one. */
  const [busy, setBusy] = useState<{ id: number; action: 'approve' | 'reject' } | null>(null);
  const [rejectTarget, setRejectTarget] = useState<EntrySubmissionInfo | null>(null);
  const [reason, setReason] = useState('');
  const reasonRef = useRef<HTMLTextAreaElement>(null);
  /** Element focused after the next render (next pending, or the panel when none is left). */
  const pendingFocusRef = useRef<string | null>(null);
  /** Element focused when the reject modal finishes closing. */
  const focusAfterModalRef = useRef<string | null>(null);

  const counts = useMemo(() => ({
    pending: submissions.filter((s) => matches(s, 'pending')).length,
    approved: submissions.filter((s) => matches(s, 'approved')).length,
    rejected: submissions.filter((s) => matches(s, 'rejected')).length,
    all: submissions.length,
  }), [submissions]);

  const visible = useMemo(
    () => submissions.filter((submission) => matches(submission, filter)).sort(byNewest),
    [submissions, filter],
  );

  useEffect(() => {
    const id = pendingFocusRef.current;
    if (!id || rejectTarget) return;
    pendingFocusRef.current = null;
    document.getElementById(id)?.focus();
  }, [submissions, rejectTarget]);

  const formatDate = (value: string | null): { iso: string; text: string } | null => {
    const instant = parseUtcDate(value);
    if (Number.isNaN(instant)) return null;
    const date = new Date(instant);
    let text: string;
    try {
      text = new Intl.DateTimeFormat(i18n.language, { dateStyle: 'short', timeStyle: 'short' }).format(date);
    } catch {
      text = date.toLocaleString();
    }
    return { iso: date.toISOString(), text };
  };

  const nameOf = (submission: EntrySubmissionInfo): string =>
    submission.clientName?.trim() || submission.clientEmail || '—';

  const pointsOf = (submission: EntrySubmissionInfo): number =>
    submission.entriesEarned ?? (submission.entryId !== null ? taskPoints.get(submission.entryId) : undefined) ?? 0;

  /** After a decision: the "Aprovar" of the next pending in the list, or the panel itself. */
  const nextFocusAfter = (submission: EntrySubmissionInfo): string => {
    const pendingVisible = visible.filter((s) => s.status === CLIENT_ENTRY_STATUS.PENDING);
    const index = pendingVisible.findIndex((s) => s.clientEntryId === submission.clientEntryId);
    const next = pendingVisible[index + 1] ?? pendingVisible[index - 1];
    if (next && next.clientEntryId !== submission.clientEntryId) return approveButtonId(next.clientEntryId);
    // Not in the "Em análise" filter the item stays: the focus goes to its badge area (the row).
    if (filter !== 'pending') return `sub-${submission.clientEntryId}-n`;
    return PANEL_ID;
  };

  const handleDecisionError = (err: unknown) => {
    const code = err instanceof ApiError ? err.code : null;
    if (code === 'SUBMISSION_ALREADY_REVIEWED') {
      toast.info(t('participantList.submissions.errors.SUBMISSION_ALREADY_REVIEWED'));
      onReload();
    } else if (code === 'SUBMISSION_ENTRY_DELETED') {
      toast.warning(t('participantList.submissions.errors.SUBMISSION_ENTRY_DELETED'));
      onReload();
    } else {
      toast.error(t('participantList.submissions.errors.network'));
    }
  };

  const approve = async (submission: EntrySubmissionInfo) => {
    if (busy) return;
    const points = pointsOf(submission);
    setBusy({ id: submission.clientEntryId, action: 'approve' });
    try {
      await approveSubmission(submission.clientEntryId);
      pendingFocusRef.current = nextFocusAfter(submission);
      onUpdate(submission.clientEntryId, {
        status: CLIENT_ENTRY_STATUS.APPROVED,
        reviewedAt: new Date().toISOString().replace(/Z$/, ''),
        entriesEarned: points,
      });
      announce(t('participantList.submissions.approvedAnnounce', { name: nameOf(submission), count: points }));
    } catch (err) {
      handleDecisionError(err);
    } finally {
      setBusy(null);
    }
  };

  const openReject = (submission: EntrySubmissionInfo) => {
    if (busy) return;
    setReason('');
    focusAfterModalRef.current = rejectButtonId(submission.clientEntryId);
    setRejectTarget(submission);
  };

  const confirmReject = async () => {
    const submission = rejectTarget;
    if (!submission || busy) return;
    const trimmed = reason.trim();
    setBusy({ id: submission.clientEntryId, action: 'reject' });
    try {
      await rejectSubmission(submission.clientEntryId, trimmed || null);
      focusAfterModalRef.current = nextFocusAfter(submission);
      onUpdate(submission.clientEntryId, {
        status: CLIENT_ENTRY_STATUS.REJECTED,
        reviewedAt: new Date().toISOString().replace(/Z$/, ''),
        rejectionReason: trimmed || null,
      });
      announce(t('participantList.submissions.rejectedAnnounce', { name: nameOf(submission) }));
      setBusy(null);
      setRejectTarget(null);
    } catch (err) {
      setBusy(null);
      focusAfterModalRef.current = PANEL_ID;
      setRejectTarget(null);
      handleDecisionError(err);
    }
  };

  const handleModalCloseAutoFocus = (event: Event) => {
    const id = focusAfterModalRef.current;
    focusAfterModalRef.current = null;
    if (!id) return;
    event.preventDefault();
    // The list re-renders first (the item may have left the "Em análise" filter).
    window.setTimeout(() => {
      (document.getElementById(id) ?? document.getElementById(PANEL_ID))?.focus();
    }, 0);
  };

  const pendingCount = counts.pending;

  if (status === 'loading') {
    return (
      <div className="flex flex-col gap-3" aria-busy="true">
        {[0, 1, 2].map((index) => <Skeleton key={index} className="h-28 rounded-lg" />)}
      </div>
    );
  }

  if (status === 'failed') {
    return (
      <Alert variant="warning">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <span>{t('participantList.submissions.loadFailed')}</span>
          <Button variant="outline" size="sm" onClick={onRetry}>{t('participantList.submissions.retry')}</Button>
        </div>
      </Alert>
    );
  }

  const emptyText = submissions.length === 0
    ? t('participantList.submissions.emptyAll')
    : filter === 'pending'
      ? t('participantList.submissions.emptyPending')
      : filter === 'approved'
        ? t('participantList.submissions.emptyApproved')
        : filter === 'rejected'
          ? t('participantList.submissions.emptyRejected')
          : t('participantList.submissions.emptyAll');

  return (
    <div id={PANEL_ID} tabIndex={-1} className={cn('flex min-w-0 flex-col gap-4 rounded-md', focusRing)}>
      <div className="flex flex-col gap-1">
        <h2 className="font-display text-xl font-bold">{t('participantList.submissions.title')}</h2>
        <p className="flex items-center gap-2 text-sm text-foreground">
          <FontAwesomeIcon
            icon={pendingCount > 0 ? faHourglassHalf : faCircleCheck}
            className={pendingCount > 0 ? 'text-warning' : 'text-success'}
            aria-hidden="true"
          />
          <span>
            {pendingCount > 0
              ? t('participantList.submissions.pendingSentence', { count: pendingCount })
              : t('participantList.submissions.noPending')}
          </span>
        </p>
      </div>

      <fieldset className="min-w-0">
        <legend className="mb-2 text-sm font-semibold text-foreground">{t('participantList.submissions.filterLegend')}</legend>
        <div className="flex flex-wrap gap-2">
          {FILTERS.map((option) => {
            const inputId = `sub-filter-${option}`;
            const checked = filter === option;
            return (
              <label
                key={option}
                htmlFor={inputId}
                className={cn(
                  'flex min-h-11 cursor-pointer items-center gap-2 rounded-full bg-surface px-4 text-sm font-semibold text-foreground',
                  'has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-ring',
                  checked ? 'border-2 border-primary bg-primary-subtle' : 'border border-input',
                )}
              >
                <input
                  id={inputId}
                  type="radio"
                  name="submission-filter"
                  value={option}
                  checked={checked}
                  onChange={() => setFilter(option)}
                  className="sr-only"
                />
                {checked && <FontAwesomeIcon icon={faCheck} aria-hidden="true" />}
                <span className="tabular-nums">{t(`participantList.submissions.filter.${option}`, { count: counts[option] })}</span>
              </label>
            );
          })}
        </div>
      </fieldset>

      {visible.length === 0 ? (
        <p className="flex flex-col items-center gap-2 rounded-lg border border-dashed border-border bg-surface px-4 py-8 text-center text-sm text-muted-foreground">
          <FontAwesomeIcon icon={submissions.length === 0 ? faFileArrowUp : faInbox} className="text-2xl" aria-hidden="true" />
          <span>{emptyText}</span>
        </p>
      ) : (
        <ul aria-label={t('participantList.submissions.listLabel')} className="flex flex-col gap-3">
          {visible.map((submission) => {
            return (
              <li key={submission.clientEntryId}>
                <SubmissionItem
                  submission={submission}
                  name={nameOf(submission)}
                  points={pointsOf(submission)}
                  busy={busy?.id === submission.clientEntryId ? busy.action : null}
                  anyBusy={busy !== null}
                  formatDate={formatDate}
                  getFile={getSubmissionFile}
                  onApprove={() => { void approve(submission); }}
                  onReject={() => openReject(submission)}
                />
              </li>
            );
          })}
        </ul>
      )}

      <Modal
        open={rejectTarget !== null}
        onOpenChange={(open) => { if (!open && !busy) setRejectTarget(null); }}
        size="sm"
        preventClose={busy?.action === 'reject'}
        title={rejectTarget ? t('participantList.submissions.rejectTitle', { name: nameOf(rejectTarget) }) : ''}
        description={rejectTarget ? t('participantList.submissions.rejectDescription', {
          task: rejectTarget.entryTitle ?? '',
          date: formatDate(rejectTarget.submittedAt)?.text ?? '—',
        }) : undefined}
        closeLabel={t('participantList.submissions.cancel')}
        initialFocus={reasonRef}
        onCloseAutoFocus={handleModalCloseAutoFocus}
        footer={(
          <>
            <Button
              variant="outline"
              disabled={busy?.action === 'reject'}
              onClick={() => setRejectTarget(null)}
            >
              {t('participantList.submissions.cancel')}
            </Button>
            <Button
              variant="danger"
              loading={busy?.action === 'reject'}
              loadingText={t('participantList.submissions.rejecting')}
              leftIcon={<FontAwesomeIcon icon={faXmark} aria-hidden="true" />}
              onClick={() => { void confirmReject(); }}
            >
              {t('participantList.submissions.rejectConfirm')}
            </Button>
          </>
        )}
      >
        <Textarea
          ref={reasonRef}
          id="sub-reject-reason"
          rows={3}
          maxLength={REJECT_REASON_MAX_LENGTH}
          showCount
          label={t('participantList.submissions.rejectReason')}
          hint={t('participantList.submissions.rejectReasonHint')}
          placeholder={t('participantList.submissions.rejectReasonPlaceholder')}
          value={reason}
          readOnly={busy?.action === 'reject'}
          onChange={(event) => setReason(event.target.value)}
        />
      </Modal>
    </div>
  );
};

interface SubmissionItemProps {
  submission: EntrySubmissionInfo;
  name: string;
  points: number;
  busy: 'approve' | 'reject' | null;
  anyBusy: boolean;
  formatDate: (value: string | null) => { iso: string; text: string } | null;
  getFile: (clientEntryId: number) => Promise<Blob>;
  onApprove: () => void;
  onReject: () => void;
}

/** Status badge of a submission (§32.3): "Em análise", "Aprovado · +N pontos" or "Recusado". */
const SubmissionStatusBadge = ({ status, points }: { status: number; points: number }) => {
  const { t } = useTranslation();
  if (status === CLIENT_ENTRY_STATUS.PENDING) {
    return (
      // Text in `foreground` over `warning-subtle` (the warning ink is only the icon), §32.3.
      <span className="inline-flex items-center gap-1.5 whitespace-nowrap rounded-full bg-warning-subtle px-2.5 py-1 text-xs font-semibold text-foreground">
        <FontAwesomeIcon icon={faHourglassHalf} className="text-warning" aria-hidden="true" />
        {t('participantList.submissions.status.pending')}
      </span>
    );
  }
  if (status === CLIENT_ENTRY_STATUS.APPROVED) {
    return (
      <Badge variant="success" icon={<FontAwesomeIcon icon={faCircleCheck} />}>
        {t('participantList.submissions.status.approved', { count: points })}
      </Badge>
    );
  }
  return (
    <Badge variant="danger" icon={<FontAwesomeIcon icon={faCircleXmark} />}>
      {t('participantList.submissions.status.rejected')}
    </Badge>
  );
};

interface DecisionButtonsProps {
  clientEntryId: number;
  /** Accessible names: "Recusar envio de Ana" / "Aprovar envio de Ana" */
  rejectLabel: string;
  approveLabel: string;
  busy: 'approve' | 'reject' | null;
  anyBusy: boolean;
  onApprove: () => void;
  onReject: () => void;
}

/** "Recusar | Aprovar" of a pending submission (§32.3), on the right. */
const DecisionButtons = ({
  clientEntryId, rejectLabel, approveLabel, busy, anyBusy, onApprove, onReject,
}: DecisionButtonsProps) => {
  const { t } = useTranslation();
  return (
    <div className="ml-auto flex flex-wrap gap-2">
      <button
        id={rejectButtonId(clientEntryId)}
        type="button"
        aria-haspopup="dialog"
        aria-label={rejectLabel}
        aria-disabled={anyBusy || undefined}
        onClick={() => { if (!anyBusy) onReject(); }}
        className={cn(
          'inline-flex min-h-11 items-center justify-center gap-2 rounded-md border border-danger bg-transparent px-3',
          'text-sm font-semibold text-danger transition-colors duration-150 hover:bg-danger-subtle',
          anyBusy ? 'cursor-default' : 'cursor-pointer',
          focusRing,
        )}
      >
        <FontAwesomeIcon icon={faXmark} aria-hidden="true" />
        {t('participantList.submissions.reject')}
      </button>
      <button
        id={approveButtonId(clientEntryId)}
        type="button"
        aria-label={busy === 'approve' ? undefined : approveLabel}
        aria-disabled={anyBusy || undefined}
        aria-busy={busy === 'approve' || undefined}
        onClick={() => { if (!anyBusy) onApprove(); }}
        className={cn(
          'inline-flex min-h-11 items-center justify-center gap-2 rounded-md bg-success px-3 text-sm font-semibold text-success-foreground',
          'transition-colors duration-150 hover:bg-success-hover',
          busy === 'approve' ? 'cursor-progress' : anyBusy ? 'cursor-default' : 'cursor-pointer',
          focusRing,
        )}
      >
        {busy === 'approve' ? (
          <>
            <Spinner size="sm" decorative />
            {t('participantList.submissions.approving')}
          </>
        ) : (
          <>
            <FontAwesomeIcon icon={faCheck} aria-hidden="true" />
            {t('participantList.submissions.approve')}
          </>
        )}
      </button>
    </div>
  );
};

/** One submission card (§32.3) with its own private viewer (§32.4). */
const SubmissionItem = ({
  submission, name, points, busy, anyBusy, formatDate, getFile, onApprove, onReject,
}: SubmissionItemProps) => {
  const { t } = useTranslation();
  const id = submission.clientEntryId;
  const nameId = `sub-${id}-n`;
  const viewerId = `sub-${id}-viewer`;
  const action = getEntryAction(submission.entryType);
  const isPurchase = submission.entryType === ENTRY_ACTION_TYPE.MANUAL_PURCHASE;
  const pending = submission.status === CLIENT_ENTRY_STATUS.PENDING;
  const approved = submission.status === CLIENT_ENTRY_STATUS.APPROVED;
  const rejected = submission.status === CLIENT_ENTRY_STATUS.REJECTED;
  const submittedAt = formatDate(submission.submittedAt);
  const reviewedAt = formatDate(submission.reviewedAt);
  const extension = (submission.fileContentType ?? '').split('/')[1]?.toUpperCase().replace('JPEG', 'JPG') ?? '';

  const [viewerOpen, setViewerOpen] = useState(false);
  const [imageUrl, setImageUrl] = useState<string | null>(null);
  const [fileState, setFileState] = useState<'idle' | 'loading' | 'failed'>('idle');
  const imageUrlRef = useRef<string | null>(null);

  const revokeImage = () => {
    if (imageUrlRef.current) URL.revokeObjectURL(imageUrlRef.current);
    imageUrlRef.current = null;
    setImageUrl(null);
  };

  // Unmounting the row (filter, decision) revokes the Blob URL.
  useEffect(() => () => {
    if (imageUrlRef.current) URL.revokeObjectURL(imageUrlRef.current);
  }, []);

  const toggleImage = async () => {
    if (viewerOpen) {
      setViewerOpen(false);
      revokeImage();
      setFileState('idle');
      return;
    }
    setViewerOpen(true);
    setFileState('loading');
    try {
      const blob = await getFile(id);
      const url = URL.createObjectURL(blob);
      imageUrlRef.current = url;
      setImageUrl(url);
      setFileState('idle');
    } catch {
      setFileState('failed');
    }
  };

  const openPdf = async () => {
    // Opened before the await, or the browser blocks it as a pop-up (§32.4).
    const tab = window.open('', '_blank');
    setFileState('loading');
    try {
      const blob = await getFile(id);
      const url = URL.createObjectURL(blob);
      if (tab) tab.location.href = url;
      else window.open(url, '_blank', 'noopener');
      window.setTimeout(() => URL.revokeObjectURL(url), PDF_REVOKE_MS);
      setFileState('idle');
    } catch {
      tab?.close();
      setFileState('failed');
    }
  };

  const statusBadge = <SubmissionStatusBadge status={submission.status} points={points} />;

  const fileError = fileState === 'failed' && (
    <p className="flex items-start gap-2 rounded-md bg-surface-2 px-3 py-2.5 text-sm text-foreground">
      <FontAwesomeIcon icon={faCircleExclamation} className="mt-0.5 text-danger" aria-hidden="true" />
      <span>{t('participantList.submissions.fileFailed')}</span>
    </p>
  );

  return (
    <article aria-labelledby={nameId} className="flex min-w-0 flex-col gap-3 rounded-lg border border-border bg-surface p-4 shadow-sm">
      <div className="flex flex-wrap items-start gap-3">
        <span
          aria-hidden="true"
          className="grid size-10 shrink-0 place-items-center rounded-md ring-1 ring-inset ring-foreground/10"
          style={action ? entryActionTileStyle(action) : undefined}
        >
          <FontAwesomeIcon icon={action?.icon ?? DEFAULT_ENTRY_ACTION_ICON} />
        </span>
        <div className="min-w-0 flex-1">
          <h3 id={nameId} tabIndex={-1} className="break-words rounded-sm font-sans text-base font-semibold focus:outline-none">
            {name}{' '}
            {submission.clientEmail && submission.clientName?.trim() && (
              <span className="break-all text-sm font-normal text-muted-foreground">{submission.clientEmail}</span>
            )}
          </h3>
          <p className="break-words text-sm text-foreground">
            {submission.entryTitle ?? ''}{' '}
            <span className="text-muted-foreground">
              · {t(isPurchase ? 'participantList.submissions.kind.purchase' : 'participantList.submissions.kind.upload')}
              {' · '}
              {t('participantList.submissions.points', { count: points })}
            </span>
          </p>
          <dl className="mt-1 flex flex-wrap gap-x-4 gap-y-1 text-sm text-muted-foreground">
            {submittedAt && (
              <div className="flex gap-1">
                <dt>{t('participantList.submissions.submittedAt')}</dt>
                <dd><time dateTime={submittedAt.iso}>{submittedAt.text}</time></dd>
              </div>
            )}
            {!pending && reviewedAt && (
              <div className="flex gap-1">
                <dt>{t(approved ? 'participantList.submissions.approvedAt' : 'participantList.submissions.rejectedAt')}</dt>
                <dd><time dateTime={reviewedAt.iso}>{reviewedAt.text}</time></dd>
              </div>
            )}
            {submission.orderNumber && (
              <div className="flex min-w-0 gap-1">
                <dt>{t('participantList.submissions.order')}</dt>
                <dd className="break-all font-mono text-foreground">{submission.orderNumber}</dd>
              </div>
            )}
            <div className="flex gap-1">
              <dt>{t('participantList.submissions.file')}</dt>
              <dd>
                {isPdf(submission)
                  ? t('participantList.submissions.filePdf')
                  : t('participantList.submissions.fileImage', { ext: extension })}
              </dd>
            </div>
          </dl>
        </div>
        {statusBadge}
      </div>

      {rejected && (
        <p className="break-words rounded-md bg-surface-2 px-3 py-2.5 text-sm text-foreground">
          <strong className="font-semibold">{t('participantList.submissions.reason')}</strong>{' '}
          <span className="whitespace-pre-line">
            {submission.rejectionReason?.trim() || t('participantList.submissions.noReason')}
          </span>
        </p>
      )}

      <div className="flex flex-wrap gap-2">
        {isImage(submission) && (
          <Button
            variant="outline"
            size="sm"
            aria-expanded={viewerOpen}
            aria-controls={viewerId}
            leftIcon={<FontAwesomeIcon icon={faImage} aria-hidden="true" />}
            rightIcon={<FontAwesomeIcon icon={viewerOpen ? faChevronUp : faChevronDown} aria-hidden="true" />}
            onClick={() => { void toggleImage(); }}
          >
            {viewerOpen ? t('participantList.submissions.hideImage') : t('participantList.submissions.viewImage')}
          </Button>
        )}
        {isPdf(submission) && (
          <Button
            variant="outline"
            size="sm"
            leftIcon={<FontAwesomeIcon icon={faFilePdf} aria-hidden="true" />}
            rightIcon={<FontAwesomeIcon icon={faArrowUpRightFromSquare} aria-hidden="true" />}
            onClick={() => { void openPdf(); }}
          >
            {t('participantList.submissions.openPdf')}
            <span className="sr-only"> {t('participantList.submissions.openPdfSuffix', { name })}</span>
          </Button>
        )}
        {pending && (
          <DecisionButtons
            clientEntryId={submission.clientEntryId}
            rejectLabel={t('participantList.submissions.rejectName', { name })}
            approveLabel={t('participantList.submissions.approveName', { name, count: points })}
            busy={busy}
            anyBusy={anyBusy}
            onApprove={onApprove}
            onReject={onReject}
          />
        )}
      </div>

      {isPdf(submission) && fileError}

      {viewerOpen && (
        <div
          id={viewerId}
          aria-busy={fileState === 'loading' || undefined}
          className="flex flex-col gap-2 rounded-md border border-border bg-transparency-grid p-2"
        >
          {fileState === 'loading' && (
            <>
              <Skeleton className="h-48 w-full" />
              <p className="text-sm text-foreground">{t('participantList.submissions.loadingImage')}</p>
            </>
          )}
          {fileError}
          {imageUrl && (
            <>
              <img
                src={imageUrl}
                alt={t('participantList.submissions.imageAlt', { name, task: submission.entryTitle ?? '' })}
                className="mx-auto block max-h-80 w-auto max-w-full object-contain"
              />
              <div className="flex flex-wrap items-center justify-between gap-2 rounded-md bg-surface px-3 py-1 text-sm text-foreground">
                <span>{t('participantList.submissions.privateNote')}</span>
                <a href={imageUrl} target="_blank" rel="noopener noreferrer" className={textLinkClasses}>
                  {t('participantList.submissions.openNewTab')}
                  <span className="sr-only"> {t('shared.opensNewTab')}</span>
                </a>
              </div>
            </>
          )}
        </div>
      )}
    </article>
  );
};

export default SubmissionsPanel;
