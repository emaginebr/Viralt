import { useCallback, useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCircleExclamation, faKey, faPlus } from '@fortawesome/free-solid-svg-icons';
import { Alert, Badge, Button, PageContainer, PageHeader, Skeleton, useConfirm } from '../../Components/ui';
import { ApiError } from '../../Services/apiHelpers';
import { useAccessToken } from '../../hooks/useAccessToken';
import { useOptionalBilling } from '../../hooks/useBilling';
import { PLAN_PAGE_URL } from '../../Components/PlanLimitNotice';
import type { AccessTokenInfo } from '../../types/accessToken';
import TokenList, { tokenNameId } from './TokenList';
import CreateTokenModal from './CreateTokenModal';
import McpHowTo, { defaultMcpUrl } from './McpHowTo';
import { LiveRegion, useLiveAnnouncer } from './CopyButton';

const isDesktop = (): boolean =>
  typeof window !== 'undefined'
  && typeof window.matchMedia === 'function'
  && window.matchMedia('(min-width: 768px)').matches;

/**
 * "Tokens de acesso" (feature 013, docs/design/access-tokens.md): personal access tokens of the
 * organizer and how to connect an AI assistant through the MCP server. Behind RequireAuth.
 */
const AccessTokenPage = () => {
  const { t } = useTranslation();
  const confirm = useConfirm();
  const {
    tokens, activeCount, maxActive, loaded,
    settings, settingsLoading, settingsError,
    loadTokens, loadSettings, revokeToken,
  } = useAccessToken();
  const { message, announce } = useLiveAnnouncer();

  const [listFailed, setListFailed] = useState<boolean>(false);
  const [modalOpen, setModalOpen] = useState<boolean>(false);
  const pageRef = useRef<HTMLDivElement>(null);

  // Feature 017 (docs/design/pricing.md §5.4): without MCP in the plan the tokens stay listed, but
  // creating one is disabled. Unknown plan (subscription not loaded) = no notice; the API decides.
  const billing = useOptionalBilling();
  const [mcpRefused, setMcpRefused] = useState<boolean>(false);
  const mcpMissing = mcpRefused || (billing?.subscription ? !billing.subscription.limits.mcp : false);

  const limitReached = loaded && activeCount >= maxActive;
  const createDisabled = !loaded || limitReached || mcpMissing;
  const createDisabledRef = useRef<boolean>(createDisabled);
  createDisabledRef.current = createDisabled;

  const mcpUrl = settings?.mcpUrl?.trim() ? settings.mcpUrl.trim() : defaultMcpUrl();

  const reloadTokens = useCallback(async (): Promise<void> => {
    setListFailed(false);
    try {
      await loadTokens();
    } catch {
      setListFailed(true);
    }
  }, [loadTokens]);

  useEffect(() => {
    void reloadTokens();
    void loadSettings();
  }, [reloadTokens, loadSettings]);

  useEffect(() => {
    const site = import.meta.env.VITE_WEBSITE_NAME || 'Viralt';
    document.title = `${t('access_tokens.title')} | ${site}`;
  }, [t]);

  const focusHeading = (): void => {
    pageRef.current?.querySelector<HTMLElement>('h1')?.focus();
  };

  const handleModalClose = (created: boolean): void => {
    setModalOpen(false);
    if (created) void reloadTokens();
  };

  const handleCloseAutoFocus = (event: Event): void => {
    // The opener became disabled (10 active tokens): the focus goes to the page title.
    if (createDisabledRef.current) {
      event.preventDefault();
      focusHeading();
    }
  };

  const focusTokenName = (patId: number): void => {
    window.setTimeout(() => {
      document.getElementById(tokenNameId(patId, isDesktop() ? 'row' : 'card'))?.focus();
    }, 0);
  };

  const handleRevoke = async (token: AccessTokenInfo): Promise<void> => {
    const accepted = await confirm({
      tone: 'danger',
      title: t('access_tokens.revoke_confirm.title', { name: token.name }),
      description: t('access_tokens.revoke_confirm.description'),
      confirmLabel: t('access_tokens.revoke_confirm.confirm'),
      cancelLabel: t('access_tokens.revoke_confirm.cancel'),
    });
    if (!accepted) return;
    try {
      const result = await revokeToken(token.patId);
      if (!result.sucesso) {
        toast.error(t('access_tokens.revoke_error'));
        return;
      }
      toast.success(t('access_tokens.revoke_success', { name: token.name }));
      focusTokenName(token.patId);
    } catch (err) {
      if (err instanceof ApiError && err.status === 404) {
        void reloadTokens();
        toast.error(t('access_tokens.revoke_not_found'));
        return;
      }
      toast.error(t('access_tokens.revoke_error'));
    }
  };

  const counter = !loaded ? (
    <Skeleton className="h-7 w-28 rounded-full" />
  ) : (
    <Badge
      id="tokens-counter"
      variant={limitReached ? 'warning' : 'neutral'}
      icon={<FontAwesomeIcon icon={limitReached ? faCircleExclamation : faKey} />}
      className="tabular-nums"
    >
      {t('access_tokens.counter', { count: activeCount, max: maxActive })}
    </Badge>
  );

  return (
    <div ref={pageRef}>
      <PageContainer variant="wide" className="flex flex-col gap-8 py-6 lg:py-8">
        <LiveRegion message={message} />
        <PageHeader
          breadcrumb={<p className="text-sm text-muted-foreground">{t('access_tokens.breadcrumb')}</p>}
          title={t('access_tokens.title')}
          description={t('access_tokens.description')}
          actions={
            <div className="flex w-full flex-wrap items-center gap-3 sm:w-auto">
              {counter}
              <Button
                variant="primary"
                className="w-full sm:w-auto"
                leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}
                disabled={createDisabled}
                aria-describedby={mcpMissing ? 'tokens-plan-note' : limitReached ? 'tokens-limit' : undefined}
                onClick={() => { setModalOpen(true); }}
              >
                {t('access_tokens.create')}
              </Button>
            </div>
          }
        />

        {mcpMissing && (
          <Alert
            id="tokens-plan-note"
            variant="info"
            title={t('access_tokens.plan.title')}
            action={(
              <Button asChild size="sm" variant="primary">
                <Link to={PLAN_PAGE_URL}>{t('planLimit.seePlans')}</Link>
              </Button>
            )}
          >
            {t('access_tokens.plan.body')}
          </Alert>
        )}

        <TokenList
          tokens={tokens}
          loading={!loaded && !listFailed}
          loadFailed={listFailed}
          limitReached={limitReached && !mcpMissing}
          maxActive={maxActive}
          onRetry={() => { void reloadTokens(); }}
          onRevoke={(token) => { void handleRevoke(token); }}
          onCreate={() => { setModalOpen(true); }}
          createDisabled={mcpMissing}
        />

        <McpHowTo
          mcpUrl={settings?.mcpUrl}
          loading={settingsLoading && !settings}
          failed={!!settingsError}
          announce={announce}
        />
      </PageContainer>

      <CreateTokenModal
        open={modalOpen}
        onClose={handleModalClose}
        mcpUrl={mcpUrl}
        onLimitReached={() => { void reloadTokens(); }}
        onPlanLimit={() => {
          setMcpRefused(true);
          if (billing) void billing.loadSubscription();
        }}
        onCloseAutoFocus={handleCloseAutoFocus}
      />
    </div>
  );
};

export default AccessTokenPage;
