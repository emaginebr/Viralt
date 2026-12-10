import { Fragment, useRef, type ReactNode } from 'react';
import { Trans, useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faBan,
  faBookOpen,
  faBullhorn,
  faChartLine,
  faClipboardCheck,
  faComment,
  faEnvelope,
  faGift,
  faHourglassHalf,
  faKey,
  faListCheck,
  faShieldHalved,
  faTrophy,
  faUnlockKeyhole,
  faUserLock,
  faUsers,
  type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import {
  Card,
  CardContent,
  CardHeader,
  CardTitle,
  Input,
  Skeleton,
  Tabs,
  cn,
  focusRing,
  type TabItem,
} from '../../Components/ui';
import { CopyButton, selectContents, type Announce } from './CopyButton';

/** Address shown when the API has no `Mcp:PublicUrl` (or `settings` failed). */
export const defaultMcpUrl = (): string =>
  `${typeof window !== 'undefined' ? window.location.origin : ''}/mcp`;

/** Labels of the "Outro cliente" block (translated); the rest of every block is literal. */
export interface OtherBlockLabels {
  url: string;
  transport: string;
  header: string;
}

export interface McpConfigBlocks {
  claudeCode: string;
  claudeDesktop: string;
  cursor: string;
  vscode: string;
  other: string;
}

/**
 * Configuration blocks of each client (contracts/frontend-ui.md, "Blocos de configuração").
 * `token` is the real value (creation step 2) or the translated placeholder.
 */
export const buildMcpBlocks = (mcpUrl: string, token: string, labels: OtherBlockLabels): McpConfigBlocks => ({
  claudeCode: `claude mcp add --transport http viralt ${mcpUrl} --header "Authorization: Bearer ${token}"`,
  // The header goes through an env variable: mcp-remote's README recommends it (Windows splits the
  // argument at the space); it works the same on macOS and Linux.
  claudeDesktop: [
    '{',
    '  "mcpServers": {',
    '    "viralt": {',
    '      "command": "npx",',
    `      "args": ["-y", "mcp-remote", "${mcpUrl}", "--header", "Authorization:` + '${VIRALT_AUTH}"],',
    `      "env": { "VIRALT_AUTH": "Bearer ${token}" }`,
    '    }',
    '  }',
    '}',
  ].join('\n'),
  cursor: [
    '{',
    '  "mcpServers": {',
    '    "viralt": {',
    `      "url": "${mcpUrl}",`,
    `      "headers": { "Authorization": "Bearer ${token}" }`,
    '    }',
    '  }',
    '}',
  ].join('\n'),
  vscode: [
    '{',
    '  "servers": {',
    '    "viralt": {',
    '      "type": "http",',
    `      "url": "${mcpUrl}",`,
    `      "headers": { "Authorization": "Bearer ${token}" }`,
    '    }',
    '  }',
    '}',
  ].join('\n'),
  other: [
    `${labels.url}: ${mcpUrl}`,
    `${labels.transport}: Streamable HTTP`,
    `${labels.header}: Authorization: Bearer ${token}`,
  ].join('\n'),
});

/** Highlights the placeholder inside a block (visual only; copying uses the string). */
const renderCode = (code: string, placeholder: string | null): ReactNode => {
  if (!placeholder || !code.includes(placeholder)) return code;
  const parts = code.split(placeholder);
  return parts.map((part, index) => (
    <Fragment key={index}>
      {part}
      {index < parts.length - 1 && (
        <mark className="rounded-sm bg-accent-subtle text-foreground">{placeholder}</mark>
      )}
    </Fragment>
  ));
};

interface CodeBlockProps {
  caption: string;
  code: string;
  /** Placeholder to highlight, or null when the block carries the real token. */
  placeholder: string | null;
  announce: Announce;
}

/** Copiable code block (design §7.4): figure + figcaption + focusable `pre`. */
const CodeBlock = ({ caption, code, placeholder, announce }: CodeBlockProps) => {
  const { t } = useTranslation();
  const preRef = useRef<HTMLPreElement>(null);
  return (
    <figure className="min-w-0 rounded-md border border-border bg-surface-2">
      <div className="flex items-center justify-between gap-2 border-b border-border px-3 py-1.5">
        <figcaption className="min-w-0 text-xs font-semibold text-muted-foreground">{caption}</figcaption>
        <CopyButton
          text={code}
          ariaLabel={t('access_tokens.copy.block_aria', { label: caption })}
          copiedMessage={t('access_tokens.copy.block_copied')}
          announce={announce}
          onSelectFallback={() => { selectContents(preRef.current); }}
        />
      </div>
      <pre
        ref={preRef}
        tabIndex={0}
        role="region"
        aria-label={caption}
        className={cn('overflow-x-auto p-3 font-mono text-sm leading-relaxed text-foreground', focusRing)}
      >
        <code>{renderCode(code, placeholder)}</code>
      </pre>
    </figure>
  );
};

const Steps = ({ items }: { items: string[] }) => (
  <ol className="flex list-decimal flex-col gap-2 pl-5 text-sm">
    {items.map((item) => (
      <li key={item}>{item}</li>
    ))}
  </ol>
);

export interface McpClientTabsProps {
  mcpUrl: string;
  /** Real token value (creation step 2 only); without it the blocks show the translated placeholder. */
  token?: string | null;
  announce: Announce;
}

/** Tabs per client (design §7.3), shared by the page section and the creation step 2. */
export const McpClientTabs = ({ mcpUrl, token, announce }: McpClientTabsProps) => {
  const { t } = useTranslation();
  const placeholder = t('access_tokens.how_to.placeholder');
  const filled = !!token;
  const tokenText = filled ? (token as string) : placeholder;
  const highlight = filled ? null : placeholder;
  const labels: OtherBlockLabels = {
    url: t('access_tokens.how_to.other.url'),
    transport: t('access_tokens.how_to.other.transport'),
    header: t('access_tokens.how_to.other.header'),
  };
  const blocks = buildMcpBlocks(mcpUrl, tokenText, labels);

  const items: TabItem[] = [
    {
      id: 'claude-code',
      label: t('access_tokens.how_to.tab.claude_code'),
      content: (
        <div className="flex flex-col gap-4">
          <Steps
            items={[
              t('access_tokens.how_to.claude_code.step1'),
              t('access_tokens.how_to.claude_code.step2'),
              t('access_tokens.how_to.claude_code.step3'),
            ]}
          />
          <CodeBlock
            caption={t('access_tokens.how_to.claude_code.block')}
            code={blocks.claudeCode}
            placeholder={highlight}
            announce={announce}
          />
        </div>
      ),
    },
    {
      id: 'claude-desktop',
      label: t('access_tokens.how_to.tab.claude_desktop'),
      content: (
        <div className="flex flex-col gap-4">
          <Steps
            items={[
              t('access_tokens.how_to.claude_desktop.step1'),
              t('access_tokens.how_to.claude_desktop.step2'),
              t('access_tokens.how_to.claude_desktop.step3'),
              t('access_tokens.how_to.claude_desktop.step4'),
            ]}
          />
          <CodeBlock
            caption={t('access_tokens.how_to.claude_desktop.block')}
            code={blocks.claudeDesktop}
            placeholder={highlight}
            announce={announce}
          />
        </div>
      ),
    },
    {
      id: 'cursor-vscode',
      label: t('access_tokens.how_to.tab.cursor_vscode'),
      content: (
        <div className="flex flex-col gap-4">
          <Steps items={[t('access_tokens.how_to.cursor.step1'), t('access_tokens.how_to.vscode.step1')]} />
          <CodeBlock
            caption={t('access_tokens.how_to.cursor.block')}
            code={blocks.cursor}
            placeholder={highlight}
            announce={announce}
          />
          <CodeBlock
            caption={t('access_tokens.how_to.vscode.block')}
            code={blocks.vscode}
            placeholder={highlight}
            announce={announce}
          />
        </div>
      ),
    },
    {
      id: 'other',
      label: t('access_tokens.how_to.tab.other'),
      content: (
        <div className="flex flex-col gap-4">
          <Steps
            items={[
              t('access_tokens.how_to.other.step1'),
              t('access_tokens.how_to.other.step2'),
              t('access_tokens.how_to.other.step3'),
            ]}
          />
          <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
            <dt className="text-muted-foreground">{labels.url}</dt>
            <dd className="min-w-0 break-all font-mono">{mcpUrl}</dd>
            <dt className="text-muted-foreground">{labels.transport}</dt>
            <dd className="font-mono">Streamable HTTP</dd>
            <dt className="text-muted-foreground">{labels.header}</dt>
            <dd className="min-w-0 break-all font-mono">{`Authorization: Bearer ${tokenText}`}</dd>
          </dl>
          <CodeBlock
            caption={t('access_tokens.how_to.other.block')}
            code={blocks.other}
            placeholder={highlight}
            announce={announce}
          />
        </div>
      ),
    },
  ];

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <Tabs items={items} label={t('access_tokens.how_to.clients_label')} defaultValue="claude-code" />
      <p className="text-xs text-muted-foreground">
        {filled
          ? t('access_tokens.created.filled_note', { placeholder })
          : t('access_tokens.how_to.placeholder_note', { placeholder })}
      </p>
    </div>
  );
};

interface IconItem {
  key: string;
  icon: IconDefinition;
}

const CAN_DO: IconItem[] = [
  { key: 'campaigns', icon: faBullhorn },
  { key: 'tasks', icon: faListCheck },
  { key: 'prizes', icon: faGift },
  { key: 'participants', icon: faUsers },
  { key: 'moderation', icon: faClipboardCheck },
  { key: 'draw', icon: faTrophy },
  { key: 'numbers', icon: faChartLine },
];

const EXAMPLES = ['1', '2', '3', '4', '5', '6', '7'];

const SECURITY: IconItem[] = [
  { key: 'share', icon: faUserLock },
  { key: 'full_access', icon: faUnlockKeyhole },
  { key: 'short_expiry', icon: faHourglassHalf },
  { key: 'revoke_leak', icon: faBan },
  { key: 'password', icon: faKey },
  { key: 'email', icon: faEnvelope },
];

const subTitleClasses = 'font-display text-lg font-semibold';

export interface McpHowToProps {
  /** Address from `settings` (empty → `{origin}/mcp`). */
  mcpUrl: string | null | undefined;
  /** `settings` still loading: the address shows a skeleton. */
  loading?: boolean;
  /** `settings` failed: the address shows the origin with the extra hint. */
  failed?: boolean;
  announce: Announce;
}

/**
 * "Como usar" section of the page (design §7, always visible). The blocks here always show the
 * placeholder (FR-012): the real token only appears in the creation step 2 (`McpClientTabs`).
 */
const McpHowTo = ({ mcpUrl, loading = false, failed = false, announce }: McpHowToProps) => {
  const { t } = useTranslation();
  const urlRef = useRef<HTMLInputElement>(null);
  const address = mcpUrl && mcpUrl.trim() ? mcpUrl.trim() : defaultMcpUrl();
  const bold = { b: <b className="font-semibold" /> };

  return (
    <Card as="section" aria-labelledby="howto-title">
      <CardHeader>
        <CardTitle id="howto-title" className="flex items-center gap-2">
          <FontAwesomeIcon icon={faBookOpen} aria-hidden="true" className="text-primary" />
          {t('access_tokens.how_to.title')}
        </CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col gap-8">
        <div className="flex flex-col gap-3">
          <h3 className={subTitleClasses}>{t('access_tokens.how_to.what_title')}</h3>
          <p className="text-sm">{t('access_tokens.how_to.what_body')}</p>
          <h3 className={subTitleClasses}>{t('access_tokens.how_to.can_do_title')}</h3>
          <ul className="grid gap-2 text-sm sm:grid-cols-2">
            {CAN_DO.map((item) => (
              <li key={item.key} className="flex items-start gap-2">
                <FontAwesomeIcon icon={item.icon} aria-hidden="true" className="mt-0.5 w-4 shrink-0 text-primary" />
                <span>
                  <Trans i18nKey={`access_tokens.how_to.can_do.${item.key}`} components={bold} />
                </span>
              </li>
            ))}
          </ul>
        </div>

        {loading ? (
          <div className="flex flex-col gap-1.5" aria-busy="true">
            <span className="text-sm font-semibold">{t('access_tokens.how_to.url_label')}</span>
            <Skeleton className="h-11 w-full" />
          </div>
        ) : (
          <Input
            ref={urlRef}
            id="mcp-server-url"
            label={t('access_tokens.how_to.url_label')}
            readOnly
            value={address}
            spellCheck={false}
            className="font-mono text-sm"
            onFocus={(event) => { event.currentTarget.select(); }}
            hint={
              failed
                ? `${t('access_tokens.how_to.url_hint')} ${t('access_tokens.how_to.url_fallback')}`
                : t('access_tokens.how_to.url_hint')
            }
            rightAddon={
              <CopyButton
                text={address}
                ariaLabel={t('access_tokens.copy.url_aria')}
                copiedMessage={t('access_tokens.copy.url_copied')}
                announce={announce}
                onSelectFallback={() => { selectContents(urlRef.current); }}
              />
            }
          />
        )}

        <McpClientTabs mcpUrl={address} announce={announce} />

        <div className="grid gap-6 lg:grid-cols-2">
          <div className="flex flex-col gap-3">
            <h3 className={subTitleClasses}>{t('access_tokens.how_to.examples_title')}</h3>
            <ul className="flex flex-col gap-2">
              {EXAMPLES.map((key) => (
                <li key={key} className="flex items-start gap-2 rounded-md bg-surface-2 px-3 py-2 text-sm">
                  <FontAwesomeIcon icon={faComment} aria-hidden="true" className="mt-0.5 shrink-0 text-muted-foreground" />
                  <span>{t(`access_tokens.how_to.examples.${key}`)}</span>
                </li>
              ))}
            </ul>
          </div>
          <div className="flex flex-col gap-3 self-start rounded-lg border border-border bg-surface-2 p-4">
            <h3 className={cn(subTitleClasses, 'flex items-center gap-2')}>
              <FontAwesomeIcon icon={faShieldHalved} aria-hidden="true" className="text-secondary" />
              {t('access_tokens.how_to.security_title')}
            </h3>
            <ul className="flex flex-col gap-2 text-sm">
              {SECURITY.map((item) => (
                <li key={item.key} className="flex items-start gap-2">
                  <FontAwesomeIcon icon={item.icon} aria-hidden="true" className="mt-0.5 w-4 shrink-0 text-muted-foreground" />
                  <span>
                    <Trans i18nKey={`access_tokens.how_to.security.${item.key}`} components={bold} />
                  </span>
                </li>
              ))}
            </ul>
          </div>
        </div>
      </CardContent>
    </Card>
  );
};

export default McpHowTo;
