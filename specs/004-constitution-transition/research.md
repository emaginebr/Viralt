# Research: Pendências de transição da constitution (004)

Este levantamento do código foi feito em 2026-11-28, na branch `004-constitution-transition`, criada
a partir da `003-frontend-vite-tailwind`.

## Estado atual (o que foi encontrado)

| Área | Situação |
|---|---|
| Autenticação backend | O pacote `NAuth` 0.5.2 está em `Viralt.API` e `Viralt.Application`. O `Startup` registra `NAuthSetting`, `IUserClient` e o esquema `BasicAuthentication` com `NAuthHandler`. `_userClient.GetUserInSession` é chamado 16 vezes em 7 controllers (Campaign, CampaignEntry, CampaignField, Client, Image, Prize e Winner). O `UserController` só encaminha 11 operações ao NAuth. Não existe tabela de usuários no banco: `Campaign.UserId`, `Brand.UserId` e `Webhook.UserId` guardam o id do NAuth |
| GraphQL admin | `AdminQuery` tem `[Authorize]`, mas **não filtra por dono**: `campaigns`, `campaignById` e as demais queries retornam dados de todos os usuários. O `CampaignPublicType` ignora `UserId` no schema único |
| Upload de imagem do usuário | `ImageController.uploadImageUser` envia ao NAuth (`UploadImageUserAsync`) |
| Indicação | `PublicController.register` resolve `request.ReferralToken` com `_clientService.GetByToken`, que busca pelo `Token` secreto. O `referralLink` da resposta já devolve o `ReferralToken`, gerado em `ClientService` com até 20 caracteres. O frontend da 003 contornou isso colocando o token secreto no `?ref=` |
| Frontend auth | Há duas camadas: a legada (`Contexts/Auth`, `Business/Impl/AuthBusiness.tsx`) e a nova (`Contexts/AuthContext.tsx`, `hooks/useAuth.ts`, `Services/apiHelpers.ts`). Ambas usam a chave `login-with-metamask:auth` e o header `Basic` |
| Telas legadas do MonexUp | Network (edit, insert, list), Product (edit, search), Order, Invoice, Profile (edit, list) e UserSearch (`/admin/teams`). Os services chamam `/api/Network`, `/api/Product`, `/api/Order`, `/api/Invoice` e `/api/Profile`, **que não existem no backend**. `HomePage/NetworkPart` e `UserPart` dependem delas. A `Pricing` traz textos do MonexUp |
| Deploy | `.github/workflows/deploy-prod.yml` faz SSH, `git pull` e `docker compose -f docker-compose-prod.yml up`. Não existe `deploy/k8s/`. A API não tem `/health` nem forwarded headers, e não aplica migrations no startup. O `frontend/nginx.conf` tem `location /api/`, mas não `/graphql`, e não tem `/healthz` |
| Testes backend | `Viralt.Tests` tem só `WinnerServiceTests`, `ImageAppServiceTests` e `MailerSendAppServiceTests` |
| E-mail | `IMailerSendAppService.SendMail(MailerInfo)`, da feature 002, serve para o e-mail de recuperação |

## R1 — Autenticação própria (US1)

- **Decision**: aplicar a skill `dotnet-auth` integralmente.
  - **Entidade**: `User` nova, na tabela `users`.
  - **Configuração**: `JwtSettings` via `IOptions` (`Jwt:Secret` com pelo menos 32 bytes e
    fail-fast, `Jwt:ExpirationDays` = 90) e esquema `JwtBearerDefaults`.
  - **Senha**: `PasswordHasher<User>` (PBKDF2).
  - **Usuário logado**: `User.GetUserId()` (claim `sub`) em todos os controllers, no lugar de
    `_userClient.GetUserInSession`.
  - **Endpoints**:
    - `POST api/auth/register`, `POST api/auth/login` e `GET api/auth/me` (da skill);
    - extensões para o FR-004 e o FR-005: `PUT api/auth/me`, `POST api/auth/change-password`,
      `POST api/auth/forgot-password` e `POST api/auth/reset-password`.
  - **Remover**: o `UserController` legado e o pacote `NAuth`, das duas csproj.
  - **Configuração do NAuth**: sai do `Startup` e dos `appsettings*.json`.
- **Rationale**: a constitution (V, Autenticação) e a skill fixam o padrão. Os endpoints extras são o
  mínimo para recuperar e trocar senha.
- **Alternatives**: manter o `UserController` com rotas antigas como fachada, rejeitado porque
  amplia o legado. Usar refresh token, rejeitado porque a skill não usa.

## R2 — Recuperação de senha (FR-004)

- **Decision**: tabela `password_reset_tokens`.
  - **Formato**: token aleatório de 32 bytes, em base64url, enviado no link. No banco fica só o
    hash SHA-256, com validade de 1 hora e uso único (`used_at`). Pedir um novo invalida os
    anteriores.
  - **Link**: `{Frontend:BaseUrl}/account/reset-password?token=...`, por e-mail via
    `IMailerSendAppService`.
  - **Resposta**: `forgot-password` responde sempre 200 com a mesma mensagem.
- **Rationale**: guardar só o hash impede o uso do token se o banco vazar. A resposta constante
  segue o FR-010.
- **Alternatives**: um JWT de reset com validade curta, rejeitado porque não dá para garantir uso
  único sem estado.

## R3 — Limite de tentativas (FR-010)

- **Decision**: há dois controles.
  1. **Por origem**: o rate limiter nativo do .NET 8 (`AddRateLimiter`, `FixedWindow`) particiona
     pelo IP do cliente, que chega via forwarded headers (R9). A política `auth` aceita 10
     requisições por minuto e se aplica a login, register, forgot e reset.
  2. **Por conta**: `failed_login_count` e `lockout_until` em `users`. Cinco falhas seguidas
     bloqueiam a conta por 15 minutos, e o login com sucesso zera o contador. Durante o bloqueio, a
     resposta é a mesma mensagem genérica de credencial inválida.
- **Rationale**: o limite por origem freia força bruta distribuída por contas, e o limite por conta
  freia ataques a uma conta específica. Não exige dependência nova.
- **Alternatives**: CAPTCHA, que fica para depois se houver abuso.

## R4 — Isolamento por dono (FR-008)

- **Decision**: o isolamento vale em todos os pontos de acesso.
  - **REST**: os controllers de Campaign, CampaignEntry, CampaignField, Prize, Winner, Client e
    Submission obtêm o `userId` da claim. Os services de domínio verificam se a campanha pertence a
    ele e devolvem 404 quando não pertence, para não revelar que a campanha existe.
  - **GraphQL admin**: cada query filtra pelo dono, com `ClaimsPrincipal` injetado no resolver.
    `campaigns` vira `Where(c => c.UserId == userId)`, e as queries por campanha (prizes, winners,
    clients, analytics) fazem join com `Campaign.UserId == userId`.
  - **Insert**: o `userId` vem sempre da claim, nunca do body.
- **Rationale**: resolve a pendência que a 003 encontrou (a lista do painel mostra campanhas de
  todos os usuários) e cumpre o SC-005. Responder 404 é o padrão para não vazar a existência de
  recursos.
- **Alternatives**: filtro global de query do EF por usuário, rejeitado porque as rotas públicas
  também leem `Campaign`.

## R5 — Dados existentes e chave estrangeira (FR-006 e FR-007)

- **Decision**: a migration `AddUsers` cria `users` e `password_reset_tokens` e adiciona
  `fk_user_campaign` em `campaigns.user_id`. Brand e Webhook recebem o mesmo tratamento:
  `fk_user_brand` e `fk_user_webhook`.
  - Antes de criar as FKs, a migration roda um SQL que **apaga as campanhas, marcas e webhooks
    órfãos** (com `user_id` sem usuário correspondente) e seus dependentes.
  - Isso só é aceitável porque o sistema não está em produção. O quickstart traz o SQL opcional
    para quem quiser **reatribuir** campanhas de teste a uma conta nova antes de aplicar a
    migration.
- **Rationale**: é a opção C da clarificação (sem migração de contas). A FK garante o SC-001 dali em
  diante.
- **Alternatives**: deixar sem FK, rejeitado porque viola as convenções de banco da constitution.
  Criar um usuário "legado" para receber as órfãs, rejeitado porque deixaria campanhas sem dono
  real.

## R6 — Indicação com código público (US2)

- **Decision**:
  - `register` passa a resolver `referralToken` com um novo `GetByReferralToken`, que busca por
    `ReferralToken` e `CampaignId` da mesma campanha.
  - O `Token` secreto **deixa de ser aceito** como código de indicação. O FR-011 permitia
    compatibilidade, mas não há links em produção.
  - Uma migration preenche `referral_token` onde estiver nulo e cria um índice único em
    `(campaign_id, referral_token)`.
  - No frontend, o link usa `referralLink`/`referralToken` da resposta, e o token secreto fica só em
    `localStorage`.
  - Endpoints de ação (`complete-entry`, `submit`, `myEntries`, `myReferrals`) continuam aceitando
    só o `Token` secreto.
- **Rationale**: fecha a falha, porque o código público não dá acesso a nada. Sem produção, não há
  links antigos a preservar.
- **Alternatives**: aceitar o token antigo por compatibilidade, desnecessário.

## R7 — Frontend da autenticação

- **Decision**:
  - Fica uma única camada de auth, a nova: `Contexts/AuthContext.tsx` + `hooks/useAuth.ts` +
    `Services/authService.ts` (fetch).
  - A camada legada sai: `Contexts/Auth/*`, `Business/Impl/AuthBusiness.tsx`, `DTO/Contexts/IAuthProvider`
    e a factory correspondente.
  - Sessão em `localStorage`, na chave `viralt:auth`, com `{ token, expiresAt, user }`. Ao iniciar,
    o frontend apaga a chave `login-with-metamask:auth`, se existir.
  - O header passa a ser `Authorization: Bearer {token}`. Um 401 limpa a sessão e leva a
    `/account/login`.
  - As telas de conta (login, cadastro, edição, troca de senha, recuperação e a nova
    `reset-password`) usam os endpoints de R1.
- **Rationale**: a constitution (VI) exige Bearer e localStorage, e ter duas camadas duplica bugs.

## R8 — Telas legadas do MonexUp

- **Decision**: **remover** as telas, os contexts, os services, a business e os DTOs de Network,
  Product, Order, Invoice, Profile, Template e UserSearch (`/admin/teams`).
  - Saem também: os links do menu, as rotas e os testes de rota correspondentes, além de
    `HomePage/NetworkPart` e `UserPart`.
  - **Pricing**: a seção da home é removida, porque não há planos definidos para o Viralt. Volta
    quando houver.
  - Os providers saem da cadeia do `ContextBuilder`.
- **Rationale**: elas chamam endpoints que não existem (`/api/Network` etc.) e dependem do NAuth.
  Migrá-las para JWT ou auditar a acessibilidade seria trabalho sobre telas mortas. A remoção
  também atende ao FR-022 (sem resto do produto anterior).
- **Alternatives**: manter atrás de flag, rejeitado porque não têm backend.

## R9 — Ajustes da API para o cluster (pedido do `devops-engineer` ao `dotnet-developer`)

- **Decision**:
  - `app.UseForwardedHeaders` com `XForwardedFor | XForwardedProto`, confiando na rede do cluster,
    conforme a skill `k8s-deploy`.
  - `GET /health` com `AddHealthChecks().AddDbContextCheck<ViraltContext>()`.
  - `Database.Migrate()` no startup, controlado por `Database:MigrateOnStartup`, que é `true` no
    cluster e `false` por padrão. O `startupProbe` da skill já prevê esse tempo.
  - CORS `AllowAnyOrigin` só em Development. Nos outros ambientes, a origem vem de
    `Cors:AllowedOrigins`.
- **Rationale**: os padrões da skill (§4) e da constitution (V) atendem ao SC-007: o primeiro deploy
  com banco vazio sobe sem passo manual.

## R10 — Deploy no cluster (US3)

- **Decision**: aplicar a skill `k8s-deploy` com `APP=viralt`, `PREFIX=VIRALT`, `BACKEND=backend`,
  `FRONTEND=frontend` e `OWNER=emaginebr`.
  - **Domínio**: `DOMAIN=viralt.emagine.com.br`, provisório e configurável. O domínio definitivo
    está fora do escopo.
  - **Removidos**: `ingress-stream.yaml`, porque não há SSE.
  - **Ingress**: `/api` e `/graphql` vão para a API, e `/` vai para o web.
  - **Workflow**: `.github/workflows/deploy-prod.yml` é **substituído** pelo template (GHCR +
    kubectl), com jobs de test, build, deploy e rollout com rollback.
  - **Secrets da pipeline**: `VIRALT_CONNECTION_STRING`, `VIRALT_JWT_SECRET`,
    `VIRALT_MAILERSEND_API_TOKEN`, `VIRALT_S3_ACCESS_KEY`, `VIRALT_S3_SECRET_KEY`, `KUBECONFIG`,
    `GHCR_PULL_TOKEN`.
  - **ConfigMap**: o resto da configuração não secreta (S3 bucket e prefixo, MailerSend from,
    `Jwt__ExpirationDays`, `Frontend__BaseUrl`, `Database__MigrateOnStartup=true`).
  - **Imagem web**: build com `VITE_API_URL` vazia, ou seja, mesma origem, porque o Ingress roteia
    `/api` e `/graphql`.
  - **nginx do frontend**: ganha `location = /healthz`. O proxy `/api/` continua só para o compose
    local, e entra também `/graphql`.
  - **Remover**: `docker-compose-prod.yml`, `.env.prod.example` e `nginx/`, se for exclusivo do
    prod (confirmar).
  - **Mantidos**: `docker-compose.yml` e `.env.example` (ambiente local).
  - **Bootstrap**: o namespace, o RBAC e o secret `KUBECONFIG` exigem o kubeconfig de admin e
    alteram o cluster compartilhado, então são executados **só com o ok do usuário**, conforme a
    regra da skill. A implementação entrega os manifestos e a pipeline validados offline
    (`kubectl kustomize`) e o roteiro de bootstrap no `deploy/k8s/README.md`.
- **Rationale**: é a opção da clarificação (preparar o deploy, sem virada) e segue a skill.
- **Banco**: o PostgreSQL do cluster não faz parte da skill. A connection string vem do secret.
  O provisionamento do banco (gerenciado da DigitalOcean ou instância existente) é pré-requisito
  operacional, registrado no quickstart.

## R11 — Acessibilidade do painel (US4)

- **Decision**:
  - **Telas auditadas**, depois de R8: CampaignSearch, CampaignBuilder (criação e edição),
    CampaignDetail, ParticipantList, SubmissionModeration, WinnerSelection, Dashboard, Login,
    UserPage (cadastro e edição), Password, Recovery e ResetPassword (nova).
  - **Ferramenta**: o mesmo harness da 003, com puppeteer-core e axe-core contra `vite preview`.
  - **Dados**: API local via docker compose no WSL2 e um script de seed (conta, campanha
    publicada, prêmios, ações, participantes, envio e ganhador) executado pela própria API.
  - **Larguras**: 375 px e 1280 px.
  - **Roteiro só por teclado**: FR-020.
  - **Correções**: pelo `react-developer`, com o `ux-designer` só se for preciso mudar um token ou
    componente.
- **Rationale**: o SC-008 pede dados reais. O harness já existe e funcionou.

## R12 — Desvios menores (US5)

- **Decision**:
  - **Francês**: remover `public/locales/fr`, tirar `fr` do `LanguageSelect` e definir
    `supportedLngs: ['pt','en','es']` com `fallbackLng: 'pt'` e `nonExplicitSupportedLngs: true`
    no i18n. Assim, um idioma salvo ou do navegador fora da lista cai em pt.
  - **Nome do pacote**: `"name": "viralt"` em `package.json`, e regenerar o lock com `npm install`.
  - **Restos do MonexUp**: grep por `monexup` e `MonexUp` em todo o `frontend/`.
- **Rationale**: o FR-021 e o FR-022 são diretos.

## R13 — Ordem de entrega (PRs)

| PR | Histórias | Agentes |
|---|---|---|
| 1 | US5 (desvios menores) + R8 (remoção das telas legadas) | `react-developer` |
| 2 | US2 (indicação) | `dotnet-developer`, `qa-developer`, `react-developer` |
| 3 | US1 (auth) + R9 (ajustes da API) | `dotnet-developer`, `qa-developer`, `react-developer`, `devops-engineer` (appsettings e compose) |
| 4 | US3 (deploy) | `devops-engineer` |
| 5 | US4 (acessibilidade) | `react-developer` (+ `ux-designer`) |
| Fechamento | Constitution: PATCH por pendência (4.0.2, 4.0.3…) | sessão principal; README e CLAUDE.md pelo `analyst` |

Cada PR atualiza a seção "Transição" quando fecha a pendência dele. A remoção de um TODO resolvido
é PATCH, como na 4.0.1.
