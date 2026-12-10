# Tasks: Servidor MCP do Viralt com tokens de acesso

**Input**: Design documents from `/specs/013-mcp-server/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/ (api-access-tokens.md,
mcp-tools.md, frontend-ui.md), quickstart.md

**Tests**: incluídos — a spec exige cobertura por teste de todas as ferramentas (SC-001) e isolamento
(SC-004).

**Agentes**: `ux-designer` → `docs/design/`; `dotnet-developer` → `backend/` (código);
`qa-developer` → `backend/Viralt.Tests`, `backend/Viralt.Mcp.Tests`; `react-developer` → `frontend/`;
`devops-engineer` → Dockerfiles, compose, `deploy/`, `.github/workflows/`, `appsettings.*.json`;
`analyst` → `docs/`, `README.md`; sessão principal → `specs/`, `CLAUDE.md`.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: pode rodar em paralelo (arquivos diferentes, sem dependência pendente)
- **[Story]**: história da spec (US1–US5)

---

## Phase 1: Setup

- [X] T001 [P] ux-designer: especificar a tela "Tokens de acesso" (lista/cartões, modal de criação com atalhos de expiração, passo "Copie seu token", seção "Como usar" com abas, selos de situação, estados vazio/limite atingido, textos pt/en/es) em `docs/design/access-tokens.md` + mockup `docs/design/mockups/access-tokens.html`, seguindo `contracts/frontend-ui.md` e o design system de `docs/design/`
- [X] T002 dotnet-developer: criar o projeto ASP.NET Core .NET 8 `backend/Viralt.Mcp/Viralt.Mcp.csproj` (referência só a `Viralt.DTO`; pacote `ModelContextProtocol.AspNetCore` na versão estável mais recente com alvo `net8.0` — conferir no NuGet; se a 2.x exigir net9, fixar na 1.4.x) e adicioná-lo a `backend/Viralt.sln`
- [X] T003 [P] qa-developer: criar `backend/Viralt.Mcp.Tests/Viralt.Mcp.Tests.csproj` (xUnit + Moq + FluentAssertions, referência a `Viralt.Mcp` e `Viralt.API` para a reflexão de rotas) e adicioná-lo a `backend/Viralt.sln`

---

## Phase 2: Foundational (bloqueia todas as histórias)

**Tokens na API (skill dotnet-architecture)**

- [X] T004 [P] dotnet-developer: DTOs `AccessTokenInfo`, `AccessTokenInsertInfo`, `AccessTokenCreatedResult`, `AccessTokenListResult`, `McpSettingsInfo` (`[JsonPropertyName]` camelCase, chaves `sucesso`/`mensagem`/`erros`) em `backend/Viralt.DTO/AccessToken/`, conforme `data-model.md`
- [X] T005 [P] dotnet-developer: mover `ModerateSubmissionRequest` de `backend/Viralt.API/Controllers/SubmissionController.cs` para `backend/Viralt.DTO/Campaign/ModerateSubmissionRequest.cs` (mesmo JSON) e ajustar os usos
- [X] T006 dotnet-developer: modelo `PersonalAccessToken` em `backend/Viralt.Domain/Models/PersonalAccessToken.cs` com situação derivada (`active`/`expiring`/`expired`/`revoked`) e geração do valor (`vrt_pat_` + 32 bytes `RandomNumberGenerator` base64url), `token_prefix` (12 chars) e `token_hash` (SHA-256 hex)
- [X] T007 dotnet-developer: `DbSet` + Fluent API da tabela `personal_access_tokens` (colunas, PK `personal_access_tokens_pkey`, FK `fk_user_personal_access_token` `ClientSetNull`, índice único em `token_hash`, índice em `user_id`) em `backend/Viralt.Infra/Context/ViraltContext.cs` e migration `PersonalAccessTokens` em `backend/Viralt.Infra/Migrations/` (`dotnet ef migrations add PersonalAccessTokens --project Viralt.Infra --startup-project Viralt.API --output-dir Migrations`)
- [X] T008 dotnet-developer: repositório genérico `PersonalAccessTokenRepository` (por hash, por usuário, contagem de ativos, revogar, `last_used_at` condicional > 1 min, marcar aviso com `WHERE expiry_notice_sent_at IS NULL`) em `backend/Viralt.Infra/Repository/PersonalAccessTokenRepository.cs` + interface em `backend/Viralt.Infra.Interfaces/Repository/`
- [X] T009 dotnet-developer: `IAccessTokenService`/`AccessTokenService` (criar, listar, revogar, validar por valor → usuário + `pat_id`, tocar último uso) em `backend/Viralt.Domain/Services/AccessTokenService.cs` e `backend/Viralt.Domain/Interfaces/Services/IAccessTokenService.cs`; registrar DI em `backend/Viralt.Application/Startup.cs`

**Autenticação por token (research R4)**

- [X] T010 dotnet-developer: `PersonalAccessTokenHandler` (`AuthenticationHandler`, esquema `PersonalAccessToken`; claims `sub`, `email`, `name`, `auth_method=pat`, `pat_id`; 401 `TOKEN_INVALID` com `WWW-Authenticate: Bearer error="invalid_token"`, mesma resposta para todos os casos; loga só `pat_id`) em `backend/Viralt.API/Auth/PersonalAccessTokenHandler.cs`
- [X] T011 dotnet-developer: policy scheme padrão `Smart` (`Bearer vrt_pat_` → `PersonalAccessToken`, senão `JwtBearer`) e política `InteractiveSession` (403 `INTERACTIVE_SESSION_REQUIRED`) em `backend/Viralt.API/Auth/InteractiveSessionRequirement.cs` e `backend/Viralt.API/Startup.cs`/`backend/Viralt.Application/Startup.cs`; aplicar `InteractiveSession` em `PUT api/auth/me`, `change-password` e `resend-confirmation` de `backend/Viralt.API/Controllers/AuthController.cs`; confirmar que `/graphql` aceita o esquema
- [X] T012 [P] qa-developer: testes do handler e da política (válido; expirado; revogado; usuário inexistente; hash inexistente; JWT continua funcionando; rotas interativas recusam token com 403; `GET api/auth/me` aceita) em `backend/Viralt.Tests/API/Auth/PersonalAccessTokenHandlerTests.cs`

**Esqueleto do MCP (research R1, R2, R5, R10)**

- [X] T013 dotnet-developer: `backend/Viralt.Mcp/Program.cs` — `AddMcpServer(serverInfo viralt + versão, instructions)` `.WithHttpTransport(Stateless = true)` `.WithToolsFromAssembly()`, `MapMcp("/mcp")`, `GET /health`, forwarded headers, logs estruturados; `appsettings.json` com `ViraltApi:BaseUrl`
- [X] T014 dotnet-developer: `backend/Viralt.Mcp/Auth/BearerPassthrough.cs` — middleware em `/mcp` que exige `Authorization: Bearer vrt_pat_…` (401 sem chamar a API) e guarda o token num serviço scoped `ICurrentToken`
- [X] T015 dotnet-developer: `backend/Viralt.Mcp/Api/ViraltApiClient.cs` + `backend/Viralt.Mcp/Api/GraphQLQueries.cs` — `HttpClient` tipado (log de cabeçalhos desligado) que repassa o token; métodos REST (GET/POST/DELETE, multipart) e GraphQL com consultas fixas; mapeamento de erros (400 → `code`/`mensagem`/`erros` da API, 401 → `TOKEN_INVALID`, 403, 404 → `NOT_FOUND`, 429 → repassa `Retry-After`, 5xx → `UPSTREAM_ERROR`); helper de paginação `{ items, totalCount, hasMore, nextSkip }` (padrão 50, máx 200); helper de patch (lê atual, aplica campos informados, envia completo)
- [X] T016 dotnet-developer: `backend/Viralt.Mcp/Limits/` — rate limiter 60/min particionado pelo SHA-256 do token (429 + `Retry-After`) e bloqueio por IP após 10 respostas 401 em 1 min por 5 min (`IMemoryCache`); `backend/Viralt.Mcp/Logging/ToolCallLogger.cs` (prefixo do token, ferramenta, status, duração — nunca argumentos ou respostas)
- [X] T017 [P] qa-developer: testes do `ViraltApiClient` (mapeamento de cada status, paginação, patch, token repassado, sem log de cabeçalho) e do `BearerPassthrough` em `backend/Viralt.Mcp.Tests/Api/ViraltApiClientTests.cs` e `backend/Viralt.Mcp.Tests/Auth/BearerPassthroughTests.cs`

**Container local**

- [X] T018 devops-engineer: `backend/Viralt.Mcp/Dockerfile` (multi-stage, contexto `./backend`, porta 8080, usuário não root) e serviço `viralt-mcp` em `docker-compose.yml` (`5100:8080`, `ASPNETCORE_ENVIRONMENT=Docker`, `ViraltApi__BaseUrl=http://viralt-api:8080`, `depends_on: viralt-api`), `backend/Viralt.Mcp/appsettings.Docker.json`; `Mcp__PublicUrl=http://localhost:5100/mcp` no `viralt-api` do compose e `.env.example`

**Checkpoint**: token válido autentica na API; MCP sobe, responde `/health` e recusa chamadas sem token.

---

## Phase 3: User Story 1 - Criar e gerenciar tokens (Priority: P1) 🎯 MVP

**Goal**: organizador cria (nome + expiração), vê uma vez, lista e revoga tokens.

**Independent Test**: criar token, ver o valor uma vez, recarregar (só prefixo), revogar (situação "Revogado").

- [X] T019 [P] [US1] dotnet-developer: `AccessTokenInsertValidator` (nome 1–60; `expiresAt` > agora + 1 h e ≤ agora + 366 dias → `EXPIRES_AT_INVALID`; `NAME_REQUIRED`/`NAME_TOO_LONG`) em `backend/Viralt.Domain/Validators/AccessTokenInsertValidator.cs`; limite de 10 ativos (`TOO_MANY_TOKENS`) no `AccessTokenService`
- [X] T020 [US1] dotnet-developer: `AccessTokenController` (`[Authorize(Policy = InteractiveSession)]`; `GET list`, `POST insert` → `value` só nesta resposta, `POST revoke/{patId}` idempotente, 404 se de outro usuário) em `backend/Viralt.API/Controllers/AccessTokenController.cs`, conforme `contracts/api-access-tokens.md`
- [X] T021 [P] [US1] qa-developer: testes de `AccessTokenService`/validador/controller (criação, hash ≠ valor, prefixo, limite de 10, datas, revogação idempotente, isolamento entre usuários, token não acessa `api/AccessToken/*`) em `backend/Viralt.Tests/Domain/Services/AccessTokenServiceTests.cs`
- [X] T022 [P] [US1] react-developer: types, service, context, hook (skill react-architecture) em `frontend/src/types/accessToken.ts`, `frontend/src/Services/accessTokenService.ts`, `frontend/src/Contexts/AccessTokenContext.tsx`, `frontend/src/hooks/useAccessToken.ts`; provider em `frontend/src/App.tsx`
- [X] T023 [US1] react-developer: página `frontend/src/Pages/AccessTokenPage/index.tsx` + `TokenList.tsx` + `CreateTokenModal.tsx` (lista/cartões, selos, contador "n de 10", revogar com `ConfirmProvider`, modal com nome + atalhos 7/30/90/365 dias/data, passo "Copie seu token" com aviso, valor descartado ao fechar) conforme `docs/design/access-tokens.md`; rota `/account/access-tokens` em `RequireAuth` e item no menu da conta; chaves `access_tokens.*` em `frontend/public/locales/{pt,en,es}/translation.json`
- [X] T024 [P] [US1] react-developer: testes Vitest (lista, criação mostra valor uma vez e some ao fechar, erros por `code`, limite desabilita botão, revogação) em `frontend/src/test/accessTokenPage.test.tsx`

**Checkpoint**: US1 funcional no painel.

---

## Phase 4: User Story 2 - "Como usar" na tela de tokens (Priority: P1)

**Goal**: o organizador aprende a conectar o assistente sem ajuda externa.

**Independent Test**: seguir só a tela e conectar o Claude Code ao MCP local.

- [X] T025 [US2] dotnet-developer: opções `McpSettings` (`Mcp:PublicUrl`) em `backend/Viralt.Application/Startup.cs` e `GET api/AccessToken/settings` (`mcpUrl`, `tokenPrefix`, `maxActive`, `maxDays`) em `backend/Viralt.API/Controllers/AccessTokenController.cs`
- [X] T026 [P] [US2] devops-engineer: `Mcp__PublicUrl` em `backend/Viralt.API/appsettings.Development.json` (`http://localhost:5100/mcp`) e no configmap `deploy/k8s/viralt/api-configmap.yaml` (`https://viralt.emagine.com.br/mcp`)
- [X] T027 [US2] react-developer: `frontend/src/Pages/AccessTokenPage/McpHowTo.tsx` — o que é o MCP, endereço com copiar, abas Claude Code / Claude Desktop (`mcp-remote`) / Cursor e VS Code / Outro cliente com blocos `pre` + "Copiar" (`aria-live` "Copiado"), ≥ 5 exemplos de pedidos, cuidados de segurança; blocos com o token recém-criado enquanto visível, senão `SEU_TOKEN_AQUI` traduzido; também renderizado no passo "Copie seu token" do modal; textos pt/en/es
- [X] T028 [P] [US2] react-developer: testes Vitest (blocos com marcador, blocos preenchidos após criação, troca de aba, copiar) em `frontend/src/test/mcpHowTo.test.tsx`

**Checkpoint**: US1 + US2 entregam tokens e instruções.

---

## Phase 5: User Story 3 - Operar campanhas pelo assistente (Priority: P1)

**Goal**: ferramentas de conta, campanhas, tarefas, campos, prêmios, imagens e catálogo.

**Independent Test**: pelo MCP Inspector/Claude Code, criar campanha com 3 tarefas e 2 prêmios, publicar e abrir `/c/{slug}`.

- [X] T029 [P] [US3] dotnet-developer: `backend/Viralt.Mcp/Tools/AccountTools.cs` (`account_get_profile`) e `backend/Viralt.Mcp/Tools/CampaignTools.cs` (`campaigns_list`, `campaign_get`, `campaign_create`, `campaign_update` patch, `campaign_set_published`, `campaign_duplicate`, `campaign_delete` destrutiva) com descrições/parâmetros em inglês e anotações, conforme `contracts/mcp-tools.md`
- [X] T030 [P] [US3] dotnet-developer: `backend/Viralt.Mcp/Catalog/EntryTypesCatalog.cs` (gerado de `EntryActionTypes.Enabled`, campos exigidos, únicos/diários, a partir de `Viralt.DTO`) e `backend/Viralt.Mcp/Tools/EntryTools.cs` (`entry_types_catalog`, `entries_list`, `entry_create`, `entry_update` patch, `entries_reorder`, `entry_delete` destrutiva)
- [X] T031 [P] [US3] dotnet-developer: `backend/Viralt.Mcp/Tools/FieldTools.cs` (`field_create`, `field_update`, `field_delete`) e `backend/Viralt.Mcp/Tools/PrizeTools.cs` (`prizes_list`, `prize_create`, `prize_update`, `prize_delete`)
- [X] T032 [P] [US3] dotnet-developer: `backend/Viralt.Mcp/Tools/ImageTools.cs` (`image_upload_campaign`: `fileName` + `contentBase64` ≤ 5 MB decodificado, multipart para `POST api/Image/campaign`, devolve `key` e `url`)
- [X] T033 [P] [US3] qa-developer: testes de cada ferramenta da US3 (rota/método/corpo enviados, patch, anotações read-only/destrutiva, erro da API repassado com `code`, 404 → `NOT_FOUND`) em `backend/Viralt.Mcp.Tests/Tools/CampaignToolsTests.cs`, `EntryToolsTests.cs`, `FieldPrizeImageToolsTests.cs`

**Checkpoint**: campanha completa criada e publicada pelo assistente.

---

## Phase 6: User Story 4 - Participantes, moderação e premiação (Priority: P2)

**Goal**: números, participantes, exportações, respostas, envios, galeria e ganhadores pelo MCP.

**Independent Test**: ranking, aprovar envio, sortear e avisar 1 ganhador pelo MCP; conferir no painel.

- [X] T034 [P] [US4] dotnet-developer: `backend/Viralt.Mcp/Tools/AnalyticsTools.cs` (`dashboard_get_analytics`, `campaign_get_analytics`) e `backend/Viralt.Mcp/Tools/ParticipantTools.cs` (`participants_list`, `participant_get`, `participants_leaderboard`, `participants_export` CSV texto, `participant_disqualify`, `participant_delete`, `answers_list`, `newsletter_export`)
- [X] T035 [P] [US4] dotnet-developer: `backend/Viralt.Mcp/Tools/SubmissionTools.cs` (`entry_submissions_list`, `entry_submission_get_file` como recurso embutido ≤ 10 MB, `entry_submission_approve`, `entry_submission_reject`, `gallery_submissions_list`, `gallery_submission_moderate`)
- [X] T036 [P] [US4] dotnet-developer: `backend/Viralt.Mcp/Tools/WinnerTools.cs` (`winners_list`, `winners_draw`, `winner_notify`, `winners_notify_all`, todas de escrita marcadas destrutivas)
- [X] T037 [P] [US4] qa-developer: testes das ferramentas da US4 (paginação, CSV como texto, arquivo como recurso, anotações destrutivas) em `backend/Viralt.Mcp.Tests/Tools/ParticipantToolsTests.cs`, `SubmissionToolsTests.cs`, `WinnerToolsTests.cs`

**Checkpoint**: todas as 42 ferramentas existem.

---

## Phase 7: User Story 5 - Token expirado, revogado ou inválido (Priority: P2)

**Goal**: recusa clara, último uso atualizado, aviso por e-mail 7 dias antes.

**Independent Test**: token com expiração próxima recebe e-mail uma vez; após expirar, 401 com orientação.

- [X] T038 [P] [US5] dotnet-developer: modelo de e-mail `access-token-expiring` em `backend/Viralt.Infra/EmailTemplates/{pt,en,es}/access-token-expiring.html` e `.txt` (campos `name`, `tokenName`, `tokenPrefix`, `expiresAt`, `days`, `manageUrl`), método no `IEmailNotificationService` e entrada no `api/dev/email-preview`
- [X] T039 [US5] dotnet-developer: `AccessTokenExpiryNoticeService` (`BackgroundService`, a cada 1 h; marca com `UPDATE … WHERE expiry_notice_sent_at IS NULL` antes de enviar; não avisa token criado já com ≤ 7 dias; falha de envio só loga) em `backend/Viralt.API/Services/AccessTokenExpiryNoticeService.cs`, registrado na API
- [X] T040 [US5] dotnet-developer: no MCP, mensagem de 401 orientando criar novo token em Conta > Tokens de acesso (texto do erro da ferramenta) e confirmação de que `last_used_at` é tocado pelo handler (T010) — ajustar `backend/Viralt.Mcp/Api/ViraltApiClient.cs` se preciso
- [X] T041 [P] [US5] qa-developer: testes do serviço de aviso (envia uma vez, ignora revogado/expirado/criado ≤ 7 dias, falha de envio não marca de novo) e do último uso (não grava duas vezes no mesmo minuto) em `backend/Viralt.Tests/API/Services/AccessTokenExpiryNoticeServiceTests.cs`; limites do MCP (61ª chamada → 429, 10 inválidos → bloqueio por IP) em `backend/Viralt.Mcp.Tests/Limits/RateLimitTests.cs`

**Checkpoint**: todas as histórias funcionais.

---

## Phase 8: Polish & Cross-Cutting

- [X] T042 qa-developer: teste de cobertura de rotas (FR-026) — reflexão sobre os controllers `[Authorize]` da API comparada ao mapa ferramenta→rota do MCP + lista de exclusões do contrato; falha se surgir rota sem destino — em `backend/Viralt.Mcp.Tests/RouteCoverageTests.cs`
- [X] T043 [P] devops-engineer: `deploy/k8s/viralt/mcp-deployment.yaml` (imagem `ghcr.io/…/viralt-mcp`, 1 réplica, probes `/health`, recursos, `ViraltApi__BaseUrl=http://viralt-api:8080` via `mcp-configmap.yaml`), `mcp-service.yaml`, path `/mcp` → `viralt-mcp` em `deploy/k8s/viralt/ingress.yaml`, `kustomization.yaml`; build/push da imagem `viralt-mcp` em `.github/workflows/deploy-prod.yml` (nada aplicado no cluster sem confirmação do usuário)
- [X] T044 [P] analyst: `docs/MCP.pt-BR.md` (o que é, conectar, tokens, lista das 42 ferramentas, limites, segurança, regra de manutenção), seção no `README.md`, `access-token-expiring` em `docs/EMAILS.pt-BR.md`
- [X] T045 sessão principal: `CLAUDE.md` — parágrafo do MCP (projeto `Viralt.Mcp`, tokens `vrt_pat_`, esquema `PersonalAccessToken` + `InteractiveSession`, `Mcp__PublicUrl`, `ViraltApi__BaseUrl`, container `viralt-mcp` 5100) e a regra "endpoint novo do organizador ganha ferramenta MCP na mesma entrega"
- [X] T046 Rodar `dotnet build backend/Viralt.sln`, `dotnet test Viralt.Tests`, `dotnet test Viralt.Mcp.Tests`, `npm test && npm run build` em `frontend/`; corrigir falhas pelo agente responsável
- [X] T047 Validar `specs/013-mcp-server/quickstart.md` §1–§8 na stack Docker (WSL2) com MCP Inspector e Claude Code (isolamento SC-004, revogação SC-005, segredo SC-006, independência SC-007, tempo de leitura SC-008) e registrar resultados em `specs/013-mcp-server/validation.md`; axe 0 violações na página de tokens (pt, 375 e 1440 px)

---

## Dependencies & Execution Order

- **Setup (T001–T003)**: sem dependências; T001 precisa terminar antes de T023/T027.
- **Foundational (T004–T018)**: depende de T002/T003; bloqueia todas as histórias. Ordem interna:
  T004/T005/T006 → T007 → T008 → T009 → T010 → T011 → T012; T013 → T014 → T015 → T016 → T017; T018
  depois de T013.
- **US1 (T019–T024)**: depende da Foundational (API de tokens); frontend depende de T001 e T020.
- **US2 (T025–T028)**: depende de US1 (página e modal existem).
- **US3 (T029–T033)**: depende só da Foundational (independente de US1/US2 para teste, criando token
  via API).
- **US4 (T034–T037)**: depende da Foundational; independente da US3 em código, mas o teste ponta a
  ponta usa campanha criada (pode ser pelo painel).
- **US5 (T038–T041)**: depende da Foundational.
- **Polish (T042–T047)**: depois de todas as histórias.

### Parallel Opportunities

- Setup: T001 ∥ T002 ∥ T003.
- Foundational: T004 ∥ T005 ∥ T006; T012 ∥ T017 (após suas bases); T018 ∥ T014–T016.
- Depois da Foundational, por agente: dotnet-developer (US3 T029–T032 ∥ entre si), react-developer
  (US1 T022–T024, depois US2), qa-developer (testes de cada fase).
- US4: T034 ∥ T035 ∥ T036 ∥ T037.
- Polish: T043 ∥ T044.

## Parallel Example: User Story 3

```text
dotnet-developer: T029 CampaignTools + AccountTools
dotnet-developer: T030 EntryTools + catálogo
dotnet-developer: T031 FieldTools + PrizeTools
dotnet-developer: T032 ImageTools
qa-developer:     T033 testes das ferramentas da US3
```

## Implementation Strategy

1. **MVP (US1 + US2)**: Setup + Foundational + tokens no painel com "Como usar" — o usuário já cria
   tokens, e o MCP já sobe e autentica (ferramentas chegam na US3).
2. **US3**: operação de campanhas pelo assistente (valor central).
3. **US4**: completa a cobertura da API (42 ferramentas).
4. **US5**: ciclo de vida do token (aviso e mensagens).
5. **Polish**: cobertura de rotas, deploy (com confirmação), docs, validação.
