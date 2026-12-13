import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faBan,
  faCalendarXmark,
  faCircleCheck,
  faClock,
  faKey,
  type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import {
  Alert,
  Badge,
  Button,
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
  SkeletonCard,
  SkeletonGroup,
  Table,
  cn,
  type BadgeVariant,
  type TableColumn,
} from '../../Components/ui';
import type { AccessTokenInfo, AccessTokenStatus } from '../../types/accessToken';
import { formatDate, formatDateTime, formatRelativeDays, toIsoUtc, toLocale } from './accessTokenFormat';

interface StatusConfig {
  variant: BadgeVariant;
  icon: IconDefinition;
}

const STATUS: Record<AccessTokenStatus, StatusConfig> = {
  active: { variant: 'success', icon: faCircleCheck },
  expiring: { variant: 'warning', icon: faClock },
  expired: { variant: 'neutral', icon: faCalendarXmark },
  revoked: { variant: 'danger', icon: faBan },
};

const isRevocable = (token: AccessTokenInfo): boolean => token.status === 'active' || token.status === 'expiring';
const isInactive = (token: AccessTokenInfo): boolean => !isRevocable(token);

/** Id of the focusable name of a token (table row header / card title), used after a revocation. */
export const tokenNameId = (patId: number, place: 'row' | 'card'): string => `token-${place}-${patId}`;

export interface TokenListProps {
  tokens: AccessTokenInfo[];
  /** First load still running (or reloading after a failure). */
  loading: boolean;
  loadFailed: boolean;
  limitReached: boolean;
  maxActive: number;
  onRetry: () => void;
  onRevoke: (token: AccessTokenInfo) => void;
  onCreate: () => void;
  /** Feature 017: the plan has no MCP; the empty state hides "Criar primeiro token". */
  createDisabled?: boolean;
}

/** "Seus tokens" card (design §4–§5): table ≥ md, cards < md, empty/limit/failure states. */
const TokenList = ({
  tokens, loading, loadFailed, limitReached, maxActive, onRetry, onRevoke, onCreate, createDisabled = false,
}: TokenListProps) => {
  const { t, i18n } = useTranslation();
  const locale = toLocale(i18n.resolvedLanguage || i18n.language);

  const statusBadge = (token: AccessTokenInfo): ReactNode => {
    const config = STATUS[token.status] ?? STATUS.active;
    return (
      <Badge variant={config.variant} icon={<FontAwesomeIcon icon={config.icon} />}>
        {t(`access_tokens.status.${token.status}`)}
      </Badge>
    );
  };

  const statusSince = (token: AccessTokenInfo): ReactNode => {
    const at = token.status === 'revoked' ? token.revokedAt : token.status === 'expired' ? token.expiresAt : null;
    if (!at) return null;
    return (
      <span className="block text-xs text-muted-foreground">
        {t('access_tokens.status_since', { date: formatDate(at, locale) })}
      </span>
    );
  };

  const dateCell = (value: string): ReactNode => (
    <time dateTime={toIsoUtc(value)}>{formatDate(value, locale)}</time>
  );

  const expiresCell = (token: AccessTokenInfo): ReactNode => (
    <>
      {dateCell(token.expiresAt)}
      {token.status === 'expiring' && (
        <span className="block text-xs text-warning">{formatRelativeDays(token.expiresAt, locale)}</span>
      )}
    </>
  );

  const lastUsedCell = (token: AccessTokenInfo): ReactNode =>
    token.lastUsedAt ? (
      <time dateTime={toIsoUtc(token.lastUsedAt)}>{formatDateTime(token.lastUsedAt, locale)}</time>
    ) : (
      <span className="text-muted-foreground">{t('access_tokens.never_used')}</span>
    );

  const prefixCell = (token: AccessTokenInfo): ReactNode => (
    <code className="font-mono text-sm">
      <span aria-hidden="true">{`${token.tokenPrefix}…`}</span>
      <span className="sr-only">{t('access_tokens.prefix_aria', { prefix: token.tokenPrefix })}</span>
    </code>
  );

  const revokeButton = (token: AccessTokenInfo, fullWidth: boolean): ReactNode =>
    isRevocable(token) ? (
      <Button
        variant="outline"
        size="sm"
        fullWidth={fullWidth}
        aria-label={t('access_tokens.revoke_aria', { name: token.name })}
        className="border-danger text-danger hover:bg-danger-subtle"
        leftIcon={<FontAwesomeIcon icon={faBan} aria-hidden="true" />}
        onClick={() => { onRevoke(token); }}
      >
        {t('access_tokens.revoke')}
      </Button>
    ) : (
      <span className="sr-only">{t('access_tokens.no_action')}</span>
    );

  const columns: TableColumn<AccessTokenInfo>[] = [
    {
      key: 'name',
      header: t('access_tokens.columns.name'),
      rowHeader: true,
      className: 'max-w-xs',
      accessor: (token) => (
        <span
          id={tokenNameId(token.patId, 'row')}
          tabIndex={-1}
          className={cn('break-words font-semibold focus:outline-none', isInactive(token) && 'text-muted-foreground')}
        >
          {token.name}
        </span>
      ),
    },
    { key: 'prefix', header: t('access_tokens.columns.prefix'), accessor: prefixCell },
    {
      key: 'status',
      header: t('access_tokens.columns.status'),
      accessor: (token) => (
        <>
          {statusBadge(token)}
          {statusSince(token)}
        </>
      ),
    },
    { key: 'createdAt', header: t('access_tokens.columns.created'), accessor: (token) => dateCell(token.createdAt) },
    { key: 'expiresAt', header: t('access_tokens.columns.expires'), accessor: expiresCell },
    { key: 'lastUsedAt', header: t('access_tokens.columns.last_used'), accessor: lastUsedCell },
    {
      key: 'actions',
      header: <span className="sr-only">{t('access_tokens.columns.actions')}</span>,
      actions: true,
      accessor: (token) => revokeButton(token, false),
    },
  ];

  const empty = !loading && !loadFailed && tokens.length === 0;

  let body: ReactNode;
  if (loadFailed && !loading) {
    body = (
      <Alert
        variant="danger"
        action={
          <Button variant="outline" size="sm" onClick={onRetry}>
            {t('access_tokens.retry')}
          </Button>
        }
      >
        {t('access_tokens.load_error')}
      </Alert>
    );
  } else if (empty) {
    body = (
      <div className="flex flex-col items-center gap-3 py-10 text-center">
        <span aria-hidden="true" className="grid size-14 place-items-center rounded-full bg-primary-subtle text-xl text-primary">
          <FontAwesomeIcon icon={faKey} />
        </span>
        <h3 className="font-display text-lg font-semibold">{t('access_tokens.empty.title')}</h3>
        <p className="max-w-md text-sm text-muted-foreground">{t('access_tokens.empty.body')}</p>
        {!createDisabled && (
          <Button variant="primary" onClick={onCreate}>
            {t('access_tokens.create_first')}
          </Button>
        )}
      </div>
    );
  } else {
    body = (
      <>
        <div className="hidden md:block">
          <Table
            columns={columns}
            rows={tokens}
            caption={t('access_tokens.list.caption')}
            rowKey={(token) => token.patId}
            loading={loading}
            loadingRows={3}
          />
        </div>
        {loading ? (
          <SkeletonGroup className="flex flex-col gap-3 md:hidden">
            <SkeletonCard />
            <SkeletonCard />
          </SkeletonGroup>
        ) : (
          <ul className="flex flex-col gap-3 md:hidden" aria-label={t('access_tokens.list.caption')}>
            {tokens.map((token) => (
              <li key={token.patId}>
                <Card className="flex flex-col gap-3 p-4">
                  <div className="flex flex-wrap items-start justify-between gap-2">
                    <h3
                      id={tokenNameId(token.patId, 'card')}
                      tabIndex={-1}
                      className={cn(
                        'min-w-0 break-words font-sans text-base font-semibold focus:outline-none',
                        isInactive(token) && 'text-muted-foreground',
                      )}
                    >
                      {token.name}
                    </h3>
                    <div className="text-right">
                      {statusBadge(token)}
                      {statusSince(token)}
                    </div>
                  </div>
                  {prefixCell(token)}
                  <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
                    <dt className="text-muted-foreground">{t('access_tokens.columns.created')}</dt>
                    <dd>{dateCell(token.createdAt)}</dd>
                    <dt className="text-muted-foreground">{t('access_tokens.columns.expires')}</dt>
                    <dd>{expiresCell(token)}</dd>
                    <dt className="text-muted-foreground">{t('access_tokens.columns.last_used')}</dt>
                    <dd>{lastUsedCell(token)}</dd>
                  </dl>
                  {revokeButton(token, true)}
                </Card>
              </li>
            ))}
          </ul>
        )}
      </>
    );
  }

  return (
    <Card as="section" aria-labelledby="tokens-list-title">
      <CardHeader className="flex-col gap-1">
        <CardTitle id="tokens-list-title">{t('access_tokens.list.title')}</CardTitle>
        <CardDescription>{t('access_tokens.list.description')}</CardDescription>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        {limitReached && (
          <Alert id="tokens-limit" variant="warning" title={t('access_tokens.limit.title')}>
            {t('access_tokens.limit.body', { max: maxActive })}
          </Alert>
        )}
        {body}
      </CardContent>
    </Card>
  );
};

export default TokenList;
