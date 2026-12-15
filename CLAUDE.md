# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Viralt é uma plataforma de campanhas virais (sorteios, concursos, widgets embarcáveis) com API .NET e frontend React.

## Constitution

A constitution do projeto está em [`.specify/memory/constitution.md`](.specify/memory/constitution.md)
e é **inegociável**: leia-a antes de planejar ou implementar qualquer mudança e siga suas regras de
stack, convenções, estrutura de pastas e responsabilidades dos agentes.

- Componentes: backend (`backend/`) + frontend (`frontend/`); deploy no cluster Kubernetes (`deploy/k8s/`), domínio de produção `https://viralt.site`.
- Agentes: `dotnet-developer` → `backend/`; `react-developer` → `frontend/`; `qa-developer` → testes em `backend/`; `ux-designer` → design; `devops-engineer` → infra/deploy; `analyst` → `docs/`.
- Alterações na constitution só via `/speckit.constitution` (ou `/generate-constitution`).
- Commits com prefixo `fix:` por padrão (GitVersion); outro prefixo (`feat:`, `major:`...) só quando o
  usuário pedir.
- O frontend está em Vite + Tailwind (feature 003); a autenticação é JWT própria e o deploy é no cluster Kubernetes (feature 004). Pendências restantes ficam na seção "Transição" da constitution.

## Important Constraints

- **Docker** runs only inside WSL2 (skill `wsl-docker`); there is no `docker` binary on Windows — never run it directly from PowerShell/Git Bash.
- When database operations are needed, use `dotnet ef` commands directly against a running PostgreSQL instance configured in appsettings.

## Build & Run Commands

### Repository layout

- `backend/` — .NET solution (`Viralt.sln`, all `Viralt.*` projects, `Dockerfile`, `.dockerignore`)
- `frontend/` — React app (Vite 6 + Tailwind CSS 4), with its own `Dockerfile` and `nginx.conf`
- `deploy/k8s/` — Kubernetes manifests (namespace `viralt`, skill `k8s-deploy`); deployed by `.github/workflows/deploy-prod.yml` (GHCR + kubectl)
- Root — `docker-compose.yml` (local environment; build contexts `./backend` and `./frontend`), `SQL/`, `docs/`, `specs/`, `.env*`

### Backend (.NET 8)

Run these from `backend/` (`cd backend`):

```bash
# Build entire solution
dotnet build Viralt.sln

# Build specific project
dotnet build Viralt.API/Viralt.API.csproj

# Run API locally (uses appsettings.Development.json)
dotnet run --project Viralt.API

# EF Core migrations (project: Viralt.Infra, startup: Viralt.API)
dotnet ef migrations add <Name> --project Viralt.Infra --startup-project Viralt.API --output-dir Migrations
dotnet ef database update --project Viralt.Infra --startup-project Viralt.API

# Unit tests (xUnit + Moq); the S3Integration test is skipped unless S3__AccessKey is set
dotnet test Viralt.Tests
dotnet ef migrations script --project Viralt.Infra --startup-project Viralt.API --idempotent
```

### Frontend (Vite + TypeScript + Tailwind)

```bash
cd frontend
npm install          # Node >= 20; no --legacy-peer-deps
npm run dev          # dev server on http://localhost:3000 (npm start is an alias)
npm run build        # tsc --noEmit && vite build -> build/
npm run preview      # serve build/ locally
npm test             # vitest run (src/test/)
```

**Note:** Uses `VITE_*` env vars via `import.meta.env` (never `process.env` / `REACT_APP_*`). `index.html` lives in `frontend/` root; entry point is `src/index.tsx`.

## Architecture

### Backend — Clean Architecture (.NET 8 / EF Core 9 / PostgreSQL)

All projects live under `backend/`:

```
Viralt.API              → Controllers, Startup (CORS, Swagger, Auth middleware)
Viralt.Application      → Centralized DI via Startup.cs extension method
Viralt.Domain           → Rich models (Models/), services (Services/), interfaces (Interfaces/)
Viralt.DTO              → Data Transfer Objects, zero dependencies
Viralt.Infra            → DbContext, Repository implementations, AppServices (S3, MailerSend)
Viralt.Infra.Interfaces → Generic repository interfaces (<TModel>), AppService contracts
Viralt.BackgroundService → Worker service
Viralt.GraphQL          → HotChocolate GraphQL schemas (Admin, Public)
Viralt.Tests            → xUnit unit tests (Domain/, Infra/ mirror the source folders)
Viralt.Mcp              → MCP server (API client only, own container)
Viralt.Mcp.Tests        → MCP tool, limit and route-coverage tests
```

**Dependency flow:** API → Application → Domain + Infra. Domain depends only on Infra.Interfaces + DTO. Infra.Interfaces has no domain dependencies (uses generics).

**Key patterns:**
- Repository interfaces use single generic `<TModel> where TModel : class` — never reference domain models directly
- Domain services receive/return DTOs at public API, work with Domain Models internally
- Services contain manual `MapToDto()` / `MapToModel()` methods
- Connection string key: `ConnectionStrings:ViraltContext`
- Auth: own JWT Bearer (skill `dotnet-auth`) — `api/auth` (register, login, me, PUT me, change-password, forgot-password, reset-password); `users` / `password_reset_tokens` tables; current user via `User.GetUserId()` (claim `sub`), never from body. Every panel endpoint and admin GraphQL query is scoped to the owner (other owners' data → 404 / empty). Lockout after 5 failures (15 min) + rate limit policy `auth` (10/min per IP)
- Referral: `?ref=` uses the participant's public `referral_token`; the secret `token` is only for the participant's own actions
- Entry methods ("métodos de pontuar", feature 005): tasks a participant completes to earn points (`campaign_entries`; points = `entries`, label = `title`, `daily`, `mandatory`, `unlock_after_points`). Action types are the fixed-value enum `EntryActionType` (DTO); 41 are enabled (`EntryActionTypes.Enabled`, feature 008): `LinkTypes` (36, VisitPage mechanism: required http(s) `target_url`, honor system) plus 6 custom, 7 question, 8 secret code, 22 wallet, 49 add-to-calendar (`event_start_at`/`event_end_at`). Feature 010 adds 50 confirm e-mail (credited when the participant opens the confirmation link, or directly if already confirmed) and 51 invite friends by e-mail (`POST api/Public/invite-friends`, up to 5 per call / 20 per participant / one invite per address per campaign, points per invite sent, `referral_limit` = invites that score) — 49 enabled. Feature 011 adds the Instagram actions (`InstagramTypes`: 2 follow profile — now out of `LinkTypes`, which has 35 — plus 52 visit profile, 53 like, 54 comment, 55 tag friends, 56 share, 57 publish post) — 55 enabled. 2/53/54/55 are once only; `target_url` holds the normalized profile/post (`InstagramUrl`), `entry_label` the required word (54) or hashtags (57), `min_mentions` the friends to tag (55, 1–5). All Instagram actions are honor system only (`complete-entry`, points immediately; `require_verification` forced false; `submit-entry` refuses them) and the UI says nothing about verification. `GET api/CampaignEntry/list/{campaignId}` returns `stats` (approved/pending/rejected) per entry. No Instagram API calls (automatic verification is future work). Feature 009 enables level 3 (only 14/15 Shopify/WooCommerce stay disabled): 3 referral (automatic credit on the friend's registration via `CreditReferral`, `referral_limit`, never daily/mandatory, one per campaign; no points without the task — the old fixed referral point is gone), 4 newsletter (consent text in `entry_label`, accepted text in `client_entries.entry_value`, CSV `GET api/Client/newsletter/{campaignId}`), 5 upload and 16 manual purchase (`ModeratedTypes`: `POST api/Public/submit-entry` multipart, policy `entry-upload` 5/min per IP, JPG/PNG/WEBP/GIF/PDF ≤ 10 MB by signature, stored **private** (S3 ACL private, `client_entries.file_key` never exposed, served only by `GET api/Client/submission-file/{id}` to the owner); `client_entries.status` 1 approved / 2 pending / 3 rejected, points only on approval via `api/Client/submissions/{id}/approve|reject`), 46 survey (`survey_data`/`answer_data` jsonb, snapshot answers; GraphQL `surveyData` is a JSON string), 47 loyalty (`min_previous_campaigns`, same owner, by e-mail). `OnceOnlyTypes` {3, 4, 47, 50, 51, 2, 53, 54, 55} cannot be daily. Per-type rules in `CampaignEntryValidator` (FluentValidation). Completion rules live in `EntryCompletionService` (same campaign, open, enabled type, mandatory first — a pending submission counts, unlock, once/daily by calendar day in the campaign timezone) and refusals return `code` (`WRONG_CODE`, `TOO_MANY_ATTEMPTS` + `retryAfterSeconds` after 5 wrong codes → 10 min via `IMemoryCache`, `INVALID_ANSWER`, `INVALID_WALLET`, and feature 009 codes such as `SUBMISSION_PENDING`, `INVALID_SURVEY`, `CONSENT_REQUIRED`, `EMAIL_REQUIRED`, `LOYALTY_NOT_ELIGIBLE`); rate limit policy `entry` (30/min per IP) on `complete-entry`. The secret code (`campaign_entries.entry_value`) is private: never in GraphQL or public responses; the owner reads it via `GET api/CampaignEntry/list/{campaignId}`. Answers (types in `AnswerTypes` 7/8/22/46) are stored in `client_entries.entry_value` / `answer_data` and listed by `GET api/Client/answers/{campaignId}` (owner only). `client_entries` is 1:N. Publishing requires at least one entry method. See `docs/METODOS_DE_PONTUAR.pt-BR.md`
- E-mails (feature 010, `docs/EMAILS.pt-BR.md`): every e-mail comes from the templates in `backend/Viralt.Infra/EmailTemplates/{pt,en,es}/` (`_layout` + `{id}.html`/`.txt`, embedded resources; `{{field}}` escaped, `{{{field}}}` raw, `{{#x}}`/`{{^x}}` blocks, `<title>` = subject) rendered by `IEmailTemplateService` and sent by `IEmailNotificationService` through `IMailerSendAppService` (skill `dotnet-mailersend`, throws `MailerSendException`); never write e-mail text in business code. Send failures are logged without link/token/body and never break the main action. Confirmation links (`email_confirmation_tokens`, SHA-256 hash, 24 h, single use): organizer `api/auth/confirm-email` + `resend-confirmation` (1/min, 5/h; `users.email_confirmed_at`; while unconfirmed the organizer cannot create or duplicate campaigns — 403 `EMAIL_NOT_CONFIRMED`, checked against the DB, also via MCP — everything else stays allowed) and participant `api/Public/send-confirmation` + `confirm-email` (`clients.email_verified`). Campaign `require_email_verification` refuses tasks with `EMAIL_NOT_CONFIRMED` and defers referral credit until both sides confirm. Rate limit `[EmailRateLimit]` (policy `email`, 10/min per IP). Preview: `GET api/dev/email-preview/{id}?lang=` (Development only). Participant e-mail language = `clients.language` → campaign language → pt
- Images (feature 007, `docs/IMAGENS.pt-BR.md`): upload only (no pasted links) via `POST /api/image/campaign` (JPG/PNG/GIF/WEBP ≤ 5 MB, type detected by file signature) through `IImageAppService` (S3, skill `dotnet-s3`). The DB stores the **relative key** (`campaigns/{userId}/{guid}.{ext}`), never the URL; reads expose `logoImageUrl`/`topImageUrl`/`bgImageUrl`/`imageUrl` (legacy `http(s)` values pass through). Saving validates ownership (`CampaignImageRules`) and `CampaignImageCleanupService` deletes replaced keys no longer referenced. Campaign background: `bg_image_mode` (1 Cover, 2 Tile, 3 Fixed) and `bg_overlay` (0–3)
- MCP server (feature 013, `docs/MCP.pt-BR.md`): `backend/Viralt.Mcp` (container `viralt-mcp`, local port 5100, production `https://viralt.site/mcp` via `deploy/k8s/viralt/ingress-stream.yaml`) is a stateless Streamable HTTP MCP server (`ModelContextProtocol.AspNetCore`) that is a pure **client of the API**: no DB, no secrets, only `ViraltApi__BaseUrl`; each of its 61 tools calls REST/GraphQL forwarding the caller's personal access token, so ownership, validation, codes and limits are the API's. Personal access tokens (`personal_access_tokens`, `api/AccessToken` settings/list/insert/revoke): value `vrt_pat_` + 32 random bytes shown once, stored as SHA-256 + 12-char prefix, expiry 1 h–366 days, max 10 active, revocation immediate, e-mail `access-token-expiring` 7 days before (`AccessTokenExpiryNoticeService`). The API authenticates them with the `PersonalAccessToken` scheme (policy scheme picks it for `Bearer vrt_pat_…`, else JwtBearer; same claims + `auth_method=pat`); policy `InteractiveSession` (JWT only, 403 `INTERACTIVE_SESSION_REQUIRED`) protects `PUT api/auth/me`, `change-password`, `resend-confirmation` and `api/AccessToken/*`. MCP limits: 60 calls/min per token, 10 invalid tokens/min per IP → 5 min block. **Rule: every new organizer endpoint gets its MCP tool (and `Tools/ToolRouteMap.cs` entry) in the same delivery** — `Viralt.Mcp.Tests/RouteCoverageTests` fails otherwise. Full owner reads for edits: `GET api/Campaign/get/{id}`, `GET api/Prize/get/{id}`
- Brands (feature 014, `docs/MARCAS.pt-BR.md`): `brands` (name, logo key, `website_url`, `contact_email` + `show_contact_email`) + `brand_profiles` (one per `BrandNetwork` 1–27, plus up to 10 extra links `network = 99` with `label`); `api/Brand` list/get/insert/update/delete/networks (MCP `brand_*`). Brand limit per account comes from the plan (feature 017, 403 `PLAN_LIMIT_REACHED` `limit: brands`); creating a brand needs a confirmed e-mail. Every new campaign needs a brand of the owner (`BRAND_REQUIRED`); the brand can change only while the campaign is unpublished and has no participants (`canChangeBrand`, `BRAND_CHANGE_NOT_ALLOWED`); a brand with campaigns cannot be deleted (`BRAND_HAS_CAMPAIGNS`), a profile used by a task cannot be removed (`BRAND_PROFILE_IN_USE`). Campaign logo = **brand logo only** (feature 015: legacy `campaigns.logo_image` discarded by migration `DiscardCampaignLegacyLogo`, always written null; brand without logo → campaign without logo). Tasks: `campaign_entries.use_brand_profile` (forced for 2/52) keeps `target_url` null and resolves it on read from the brand profile of the task network (type 1 → brand website); otherwise the link must belong to the brand (`BrandUrlRules`: profile prefix, or network host + brand profile when the content URL has no profile, or brand website/extra link; x.com≡twitter.com) → `BRAND_PROFILE_MISSING` (+`network`) / `URL_NOT_FROM_BRAND`. Public GraphQL exposes only `brand { name logoImageUrl websiteUrl contactEmail profiles }`. Participant e-mails go out as "{brand} via Viralt" with reply-to = brand contact e-mail
- Campaign performance (feature 015, `docs/DESEMPENHO.pt-BR.md`): `GET api/Campaign/performance/{campaignId}` (owner; MCP `campaign_get_performance`) computes on read — new participants per day in the campaign timezone (`Domain/Utils/CampaignTimeZone`, zero days filled, max 366 days) and per task approved completions / points / distinct participants (disqualified and pending/rejected excluded). Panel `/campaigns/:id` shows it with own SVG charts (`Components/charts/`, no chart library, data table equivalent) plus the builder preview (`campaignToFormState` in `Services/campaignFormMapping.ts` + `buildPreviewModel`, same bands as the builder). Campaign list filters `q`/`status`/`brand` live in the URL; brand is filtered server-side (`where: { brandId: { eq } }`; MCP `campaigns_list.brandId`)
- Teams (feature 016, `docs/TIMES.pt-BR.md`): every user owns an implicit team (`team_members` owner/member, no member limit; the team exists only on paid plans — on Free the owner cannot invite and existing members are suspended until an upgrade, see feature 017) and invites by e-mail (7 days, single use, only that address, 30/day) or link (1–30 days, `maxUses` 1–100 or unlimited, URL shown once; token `vrt_inv_` stored as SHA-256) — `api/Team` (owner: get, invite-email, invite-link, revoke, remove member, `PUT member/{id}/permissions`; member: memberships, leave), `api/TeamInvite/{token}` (anonymous preview) and `POST api/TeamInvite/accept` (interactive session, not in MCP). Members read every brand of the owner and its campaigns (no participant PII); `brand_write_permissions` grants write per brand (campaigns, PII/exports, brand data). Creating/deleting brands and managing the team stay owner-only. **All access goes through `IAccessService`** (levels Read/Write/PersonalData/Owner, `CampaignOwnership.GetCampaign`, `ReadableOwnerIds` for GraphQL admin) following `specs/016-teams/contracts/access-matrix.md`: no access → 404, reader writing → 403 `ACCESS_WRITE_REQUIRED`, owner action → 403 `ACCESS_OWNER_REQUIRED`. `campaigns.user_id` is always the brand owner (update never changes it; `created_by_user_id` = who created). Brands and campaigns expose `owner {userId name}` + `access {role canWrite canViewPersonalData}`; image upload takes `brandId` (owner's folder). **Confirmed e-mail is mandatory**: global `RequireConfirmedEmailFilter` → 403 `EMAIL_NOT_CONFIRMED` on every authenticated action (REST, GraphQL admin, MCP) except `[AllowUnconfirmedEmail]` (`GET/PUT api/auth/me`, change-password, confirm-email, resend-confirmation); 30 s cache invalidated on confirm/e-mail change. Panel: `/team`, public `/invite/:token`, `/account/confirm-email` (with token confirms; without token = gate that `RequireAuth` redirects to)
- Plans and payments (feature 017, `docs/PLANOS.pt-BR.md`): fixed catalog `PlanCatalog` (DTO) — Free (1 campaign, 1 brand, no team/MCP, Instagram actions 2/53–57 blocked, Viralt badge), Basic R$ 49,90 (10/3, team, all social actions, no badge), Business R$ 99,90 (unlimited/10, + MCP), Enterprise R$ 199,90 (unlimited); monthly only; `users.plan_key` (default `free`) + `plan_renews_at`. Every limit goes through `IPlanLimitService` (`EnsureCanCreateCampaign`/`Brand`, `EnsureTeamAllowed`, `EnsureCanJoinTeam`, `EnsureMcpAllowed`, `EnsureEntryTypeAllowed`, `HasViraltBadge`) on the **brand owner's** plan → 403 `PLAN_LIMIT_REACHED` (`limit`, `current`, `max`, `requiredPlan`); effective plan from `IPlanService` (30 s cache, invalidated on every plan change; grace `Payments:GraceDays` after `plan_renews_at`). PAT on a plan without MCP → 403 `PLAN_LIMIT_REACHED` `limit: mcp`. `showViraltBadge` in GraphQL (public/admin) and in the participant e-mail layout. Payment provider is Asaas (`IAsaasAppService`, skills `dotnet-asaas` / `pagamento-asaas`) but its name, ids and URLs never reach users (responses, e-mails, frontend). `api/Billing` (plans anonymous; subscription, plan/preview, `PUT plan` (downgrade scheduled, `free` = cancel at period end, current plan = undo), `DELETE subscription`, subscription/card, profile, saved-card, orders, `orders/{id}/payment`, `orders/{id}/boleto.pdf`, `orders/{id}/cancel`; writes are `InteractiveSession` + rate limit `payment` 10/min per IP; codes `payment_refused` 402, `payment_required` 402, `subscription_pending` 409, `billing_profile_required` 400, `saved_card_unavailable`, `payments_unavailable`). Checkout in-site (PIX, boleto, card; `creditCardHolder`), card number/CVV never stored or logged (`[SensitivePayload]`), saved card only as token encrypted by `ISecretProtector`. Payments apply only after re-reading `GET payments/{id}` (status + value, mismatch → `review`, conditional `TryMarkApplied`, per-account lock against double click). Webhook `POST api/webhooks/payments` (anonymous, `asaas-access-token` compared in constant time, idempotent `payment_events`, always 200 after storing). `PaymentReconciliationService` (hosted) checks pending/overdue, applies scheduled changes/cancellations, overdue notices and falls back to Free after the grace (`plan-downgraded`). Feature 019: the provider generates the next monthly charge right after subscribing; a pending `renewal` due later than now + `Payments:RenewalNoticeDays` is **upcoming** — not in `pendingOrderId` (no "Pagamento pendente" alert), it feeds `nextDueDate`/`nextChargeAmount`/`nextChargeOrderId` and can be paid early; inside the window it shows "vence em {data}". `OrderInfo`/`PaymentCheckout` expose `upcoming` and `canCancel` (`BillingService.CanCancel` = pending and not renewal, the same rule `CancelOrderAsync` enforces); a renewal is never canceled alone — the subscription is. MCP `billing_plans_list`, `billing_subscription_get`, `billing_orders_list` (other billing routes excluded in `ToolRouteMap`). Panel: pricing `/#planos`, `/account/plan`, `/account/plan/checkout?plan=`
- Payment wizard and dashboard overview (feature 018, `docs/design/payment-wizard.md`, `docs/design/dashboard.md`): **no modal/dialog/`useConfirm` anywhere in the plan/payment flow** (`billingNoModals.test.tsx`); confirmations are in-page. Checkout `/account/plan/checkout` is a 5-step wizard (plan → payer → method → payment → done) whose state lives only in the URL (`plan`, `step`, `method`, `order`; advance = push, `resolveStep` in `CheckoutPage/wizardState.ts` corrects with replace, paid order → `done`); PIX/boleto are generated only on the payment step (button "Gerar"), so reload/back never creates a charge; card data stays in `CreditCardForm` state (never URL/storage). Paying an order = `/account/plan/checkout?order={id}`. Action pages `/account/plan/change` (`?plan=&step=confirm`), `/account/plan/card`, `/account/plan/payer?return=`, `/account/plan/cancel`; old `/account/plan?plan=` redirects to change. Dashboard (`/admin`, `Pages/DashboardPage`): welcome, billing alert, plan + limits (`GET api/Billing/subscription` usage/limits; ≥80% warning, 100% upgrade CTA) and general stats from `GET api/Dashboard/overview?days=7|30|90&tz=` (`DashboardOverviewService`: readable owners via `IAccessService`, same counting rules as feature 015 — no disqualified, approved completions only, no PII; `INVALID_PERIOD` 400; MCP `dashboard_get_overview`)
- Homologation and E2E (feature 020, `docs/E2E.pt-BR.md`): `Deployment:Stage` (`Development`|`Homologation`|`Production`, missing/invalid = Production; cluster configmap and local compose = Homologation until `viralt.site` is promoted) exposed by anonymous `GET api/environment` (`{stage, payments: disabled|sandbox|production}`). Test-only shortcut `POST api/testing/confirm-email` (header `X-Viralt-Test-Key` = `Testing:ApiKey`, secret `VIRALT_TEST_API_KEY`; only e-mails `@{Testing:EmailDomain}` = `e2e.viralt.test`) answers 404 with no body in Production, without key or with a wrong key (constant-time compare, never logged); outside Production e-mails to the test domain are suppressed (logged, not sent). `POST api/Campaign/end/{id}` (Write access; status 3 Ended, idempotent, 409 `CAMPAIGN_ARCHIVED`; MCP `campaign_end`; panel button "Encerrar campanha" with inline confirmation). `backend/Viralt.E2ETests` (xUnit + Playwright, never run by the deploy) runs the full flow (register → Basic by card in Sandbox → brand → campaign → 15 participants → draw → end) against local docker or the cluster (`E2E__*` env vars, Skipped without `E2E__BaseUrl`; refuses `stage=production` or non-sandbox payments; report in `TestResults/e2e/{runId}`); manual workflow `.github/workflows/e2e.yml`
- `/health` (DB check), forwarded headers, `Database:MigrateOnStartup`; dev seed: `ASPNETCORE_ENVIRONMENT=Development dotnet run --project Viralt.API -- --seed` (account `demo@viralt.local` / `Demo1234!`, campaign `demo`)
- Design-time factory: `backend/Viralt.Infra/Context/ViraltContextFactory.cs`

**Database conventions (PostgreSQL):**
- Table names: `snake_case` plural (`users`, `campaigns`, `client_entries`)
- Column names: `snake_case` (`user_id`, `created_at`)
- PKs: `bigint` with identity, named `{entity}_id`
- Timestamps: `timestamp without time zone`
- FKs: `DeleteBehavior.ClientSetNull`, named `fk_{parent}_{child}`

### Frontend — React 18 + TypeScript + Context API

```
frontend/src/
├── Contexts/        → Auth, Image, Campaign, Client, Prize, CampaignEntry, Winner, PublicCampaign (Context+Provider)
├── Services/        → fetch-based API services (authService, campaignService, publicService…)
│   └── apiHelpers.ts             → getHeaders(auth) (Bearer), session in localStorage `viralt:auth`, 401 → login
├── Pages/           → Route page components
├── Components/      → Shared UI components
│   └── ui/          → Design system base components (Button, Input, Modal, Alert, Table, Tabs, DropdownMenu…)
├── styles/          → index.css (Tailwind) + theme.css (design tokens, copy of docs/design/theme.css)
├── test/            → Vitest setup and tests
├── hooks/           → Custom hooks (useAuth, useCampaign, useClient, usePrize, useWinner…)
├── types/           → TypeScript type definitions (auth.ts, campaign.ts, client.ts…)
└── i18n.tsx         → i18next configuration (pt, en, es; fallback pt)
```

**Provider chain** (nested explicitly in App.tsx):
`AuthProvider → ImageProvider → BrandProvider → TeamProvider → BillingProvider → CampaignProvider → ClientProvider → PrizeProvider → CampaignEntryProvider → WinnerProvider → PublicCampaignProvider → AccessTokenProvider → ConfirmProvider`

Campaign builder (`Pages/CampaignBuilderPage/`): 7 steps (basic → entries → prizes → login → appearance → settings → review), one component per step in `steps/`, state in `index.tsx`; live preview renders `Components/CampaignPageView` (shared with the public page `/c/:slug`, container queries only) from the in-memory form via `Services/campaignPreviewModel.ts`. Layout is decided by the builder container width (container queries + `hooks/useContainerWidth.ts`), not the viewport: `wide` ≥ 1280 px (vertical steps + preview 375 px), `medium` 896–1279 (horizontal stepper + preview at 0.75), `narrow` < 896 (stepper + "Ver preview" modal); see `docs/design/builder-layout.md`. Public page layout (feature 012, `docs/design/campaign-page-layout.md`): `CampaignPageView` is `@container/page` — one column below 896 px, two columns from 896 px (`@4xl/page:`; page `max-w-6xl`) with the hero spanning both, registration/progress + tasks on the left and prizes, ranking (winners when ended) and terms in the `aside`; same DOM order at every width (no CSS `order`); band in JS via `getPageBand` (`hooks/useContainerWidth.ts`), preview always `compact`. Tasks render with `EntryMethodCard density="compact"` (row + accordion, one open, bodies stay mounted with `hidden`; `comfortable` is the default for the widget); `sticky` is allowed only for the phone bar (`CampaignPageView/StickyBar.tsx`), never `fixed`. Entry action catalog: `Services/entryActionCatalog.ts`; participant task state: `Services/entryMethodState.ts`.

Panel routes (`/campaigns/*`, `/brands/*`, `/admin/*`, `/account/edit-account`, `/account/change-password`, `/account/access-tokens`, `/account/plan`, `/account/plan/checkout`, `/account/plan/change`, `/account/plan/card`, `/account/plan/payer`, `/account/plan/cancel`, `/team`) are wrapped in `RequireAuth` (accounts with an unconfirmed e-mail are redirected to `/account/confirm-email`).

**Architecture files** (fetch-based, following react-architecture skill):
- Types in `src/types/` — include `sucesso`, `mensagem`, `erros` (Portuguese API response keys)
- Services in `src/Services/` — class-based with `handleResponse` and `getHeaders(true)`
- Contexts in `src/Contexts/` — combined Context+Provider, `useCallback` on all methods
- Hooks in `src/hooks/` — thin wrappers with null-check

**Styling:** Tailwind CSS 4 with the Viralt design system (feature 006, `docs/design/`): theme derived from the logo (light content with dark navigation via `data-tone="dark"`, see `docs/design/tokens.md`) (`docs/viralt-logo.png`; magenta `primary`, violet `secondary`, amber `accent`, `--gradient-brand`), display font Fredoka + text Figtree. `frontend/src/styles/theme.css` is a literal copy of `docs/design/theme.css`. The logo is rendered only via `Components/BrandLogo` (variants/favicons in `public/assets/brand/`, generated by `docs/design/brand/generate-brand-assets.cjs`). Campaign area colors (organizer primary/background, `data-tone`) go through `Components/campaignTheme.ts`; legacy `#ffffff` background = brand default. The old "Bilhete Premiado" is archived in `docs/design/archive/`. The default Tailwind palette is disabled — only theme tokens exist (`bg-primary`, `text-foreground`, `border-input`…). Build screens from `Components/ui/`; no Bootstrap, MUI or ad-hoc colors. Modals/menus/tabs use Radix, toasts use sonner, icons use FontAwesome, fonts are self-hosted (`@fontsource-variable`).

**Case sensitivity:** Directory casing matters for Docker/Linux builds. Actual casing on disk: `Contexts/` (uppercase C), `Services/` (uppercase S), `hooks/` (lowercase), `types/` (lowercase). All imports must match.

## Environment Variables

### Backend (appsettings / docker-compose)
- `ConnectionStrings__ViraltContext` — PostgreSQL connection string
- `ASPNETCORE_ENVIRONMENT` — Development | Docker | Production
- `Jwt__Secret` (secret, ≥ 32 bytes — API refuses to start without it), `Jwt__Issuer` / `Jwt__Audience` (`viralt`), `Jwt__ExpirationDays` (90)
- `Mcp__PublicUrl` — MCP address shown on the access tokens page (`GET api/AccessToken/settings`; local `http://localhost:5100/mcp`)
- `Frontend__BaseUrl` — base of the password-reset link; `Cors__AllowedOrigins__N` — allowed origins outside Development; `Database__MigrateOnStartup` — apply EF migrations at startup (true in the cluster)
- `MailerSend__ApiToken` (secret), `MailerSend__FromEmail` (`noreply@viralt.site`, verified domain), `MailerSend__FromName`, `MailerSend__ApiUrl` — direct MailerSend e-mail (winner notifications)
- `Asaas__Environment` (`Sandbox` local / `Production` cluster), `Asaas__ApiKey` + `Asaas__WebhookToken` (secrets; GitHub `VIRALT_PAYMENT_API_KEY` / `VIRALT_PAYMENT_WEBHOOK_TOKEN`, same names in the local `.env` with Sandbox values — the cluster (`viralt.site`) is **homologation** until promoted (`Deployment__Stage`), still one name per variable, never `*_HOMOLOG_*`; empty key = payments disabled, only Free), `Asaas__ApiUrl`, `Asaas__UserAgent`, `Asaas__TimeoutSeconds` — payment provider (skill `dotnet-asaas`); the deploy accepts a production or Sandbox key and writes `Asaas__Environment` to the cluster Secret from its prefix
- `Security__SecretEncryptionKey` (secret, base64 32 bytes, GitHub `VIRALT_SECRET_ENCRYPTION_KEY`) — AES-GCM key of saved card tokens; never rotate once cards are saved (without it cards are not saved)
- `Payments__PixExpirationHours` (24), `BoletoDueDays` (3), `PlanPeriodDays` (30), `GraceDays` (7), `RenewalNoticeDays` (5), `OverdueSecondNoticeDays` (3), `MinimumChargeBrl` (5.00)
- `S3__BucketName` (`emagine`), `S3__Prefix` (`viralt/`), `S3__Region`, `S3__ServiceUrl`, `S3__PublicBaseUrl`, `S3__AccessKey` / `S3__SecretKey` (secrets; in `.env` as `VIRALT_S3_ACCESS_KEY` / `VIRALT_S3_SECRET_KEY`, old `S3_ACCESS_KEY` / `S3_SECRET_KEY` still accepted by `docker-compose.yml`) — direct S3 storage

**Real S3 in every environment** (Development, local Docker, Production): DigitalOcean Spaces `nyc3`, bucket `emagine`, prefix `viralt/`, `S3__ServiceUrl=https://nyc3.digitaloceanspaces.com`, `S3__PublicBaseUrl=https://emagine.nyc3.digitaloceanspaces.com` (defaults in appsettings, `docker-compose.yml`, `.env.example` and the k8s configmap). Never use MinIO, s3mock or any fake S3, not even in local validation; only the keys `VIRALT_S3_ACCESS_KEY` / `VIRALT_S3_SECRET_KEY` vary per environment.

No intermediary service is used (constitution v3.0.0, Principle X): e-mail and storage go through `IMailerSendAppService` / `IImageAppService` in `Viralt.Infra/AppServices`. Missing MailerSend/S3 config fails on first use, not at startup.

### Frontend (.env, build-time)
- `VITE_API_URL` — Backend API base URL (e.g., `http://localhost:5000`); empty = same origin
- `VITE_SITE_BASENAME` — Vite `base` and router basename (default `/`)
- `VITE_PROJECT_NAME`, `VITE_WEBSITE_NAME` — display name / `<title>`

## Custom Skills

This repo has 38 Claude skills in `.claude/skills/` (plus agents in `.claude/agents/`). The two most critical:
- **dotnet-architecture** — Full clean architecture guide for backend entities (11-step process)
- **react-arch** — Frontend entity scaffolding guide (Types → Service → Context → Hook → Provider)

Invoke with `/dotnet-architecture` or `/react-arch` when adding new entities.
