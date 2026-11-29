# Tasks: Resolver as pendências de transição da constitution

**Input**: Design documents from `/specs/004-constitution-transition/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md

**Tests**: a spec pede testes de segurança e de isolamento (SC-004, SC-005) e uma auditoria de
acessibilidade (SC-008). Os testes de backend ficam com o `qa-developer`, e os de frontend com o
`react-developer`.

**Organization**: as tarefas estão agrupadas por história. O agente responsável aparece entre
colchetes depois do rótulo da história, conforme a constitution IV:
- `[MAIN]`: sessão principal, que só mexe em `specs/`, `.specify/` e `CLAUDE.md`.
- `[DOTNET]`: `dotnet-developer`.
- `[QA]`: `qa-developer`.
- `[REACT]`: `react-developer`.
- `[UX]`: `ux-designer`.
- `[DEVOPS]`: `devops-engineer`.
- `[ANALYST]`: `analyst`.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: pode rodar em paralelo, porque mexe em arquivos diferentes e não depende de tarefas
  pendentes.
- **[Story]**: história da spec (US1 a US5).

---

## Phase 1: Setup

**Purpose**: linha de base e inventário antes de mexer no código.

- [X] T001 [MAIN] Registrar a linha de base em `specs/004-constitution-transition/baseline.md`:
  - a saída de `grep -rn "GetUserInSession\|IUserClient\|NAuth" backend --include=*.cs --include=*.csproj --include=*.json` (sem `bin/` e `obj/`);
  - a saída de `grep -rln "login-with-metamask\|Basic " frontend/src`;
  - a saída de `grep -rli monexup frontend --exclude-dir=node_modules --exclude-dir=build`;
  - a lista de rotas de `frontend/src/App.tsx`.
- [X] T002 [P] [MAIN] Confirmar que `dotnet build backend/Viralt.sln`, `dotnet test backend/Viralt.Tests` e `cd frontend && npm run build && npm test` passam na branch, e registrar o resultado em `baseline.md`.

---

## Phase 2: Foundational (bloqueia US1 e US4)

**Purpose**: remover as telas legadas do MonexUp (research R8). Elas dependem do NAuth e de
endpoints inexistentes. Sem essa limpeza, a US1 teria de migrar código morto, e a US4 teria de
auditar telas sem backend.

- [X] T003 [REACT] Remover as páginas `frontend/src/Pages/{NetworkEditPage,NetworkInsertPage,NetworkListPage,ProductEditPage,ProductSearchPage,OrderSearchPage,InvoiceSearchPage,ProfileEditPage,ProfileListPage,UserSearchPage}/` e as rotas delas em `frontend/src/App.tsx` (`/network/*`, `/admin/{network,teams,orders,invoices,products,team-structure}`).
- [X] T004 [REACT] Remover os contexts, services, business e DTOs legados:
  - `frontend/src/Contexts/{Network,Profile,Product,Order,Invoice,Template}/`;
  - `frontend/src/Services/Impl/{NetworkService,ProfileService,ProductService,OrderService,InvoiceService,TemplateService}.tsx`;
  - os pares correspondentes em `frontend/src/Business/` e `frontend/src/DTO/`.

  Depois, tirar esses providers da cadeia do `ContextBuilder` em `frontend/src/App.tsx` e ajustar `Services/ServiceFactory.tsx`.
- [X] T005 [REACT] Remover `frontend/src/Pages/HomePage/{NetworkPart,UserPart,Pricing}.tsx` e os usos deles em `HomePage/index.tsx`, além dos itens de menu legados em `frontend/src/Components/Header.tsx` e `Footer.tsx`. Ajustar os links da `DashboardPage` que apontam para `/admin/network`.
- [X] T006 [REACT] Limpar as chaves de i18n que ficaram sem uso em `frontend/public/locales/{pt,en,es}/translation.json` e atualizar `frontend/src/test/routes.test.tsx`: as rotas removidas devem levar ao 404.
- [X] T007 [MAIN] Rodar `npm run build && npm test` em `frontend/` e confirmar com grep que não sobrou import das pastas removidas.

**Checkpoint**: o frontend compila sem as telas legadas. US2, US3 e US5 podem começar em paralelo.

---

## Phase 3: User Story 1 - Organizador entra com conta própria do Viralt (Priority: P1) 🎯 MVP

**Goal**: login, cadastro, recuperação e troca de senha próprios com JWT. Cada organizador vê só as
próprias campanhas. Nada de NAuth.

**Independent Test**: quickstart §2.
1. Cadastrar A e B.
2. B não enxerga as campanhas de A em REST nem em GraphQL.
3. O esquema Basic recebe `401`.
4. O reset por link funciona uma vez só.
5. O grep por NAuth vem vazio.

### Backend

- [X] T008 [US1] [DOTNET] Seguindo `/dotnet-auth` e `/dotnet-architecture`, criar:
  - `backend/Viralt.DTO/Settings/JwtSettings.cs`;
  - `backend/Viralt.DTO/Auth/AuthDtos.cs`: `RegisterInfo`, `LoginInfo`, `AuthResult` (`token`, `expiresAt`, `user`), `UpdateProfileInfo`, `ChangePasswordInfo`, `ForgotPasswordInfo`, `ResetPasswordInfo`;
  - `backend/Viralt.DTO/Users/UserInfo.cs`.

  Os nomes de propriedade em camelCase devem seguir `contracts/auth-api.md`.
- [X] T009 [US1] [DOTNET] Criar `backend/Viralt.Domain/Models/User.cs` e `PasswordResetToken.cs` conforme `data-model.md` §1 e §2, e mapear em `backend/Viralt.Infra/Context/ViraltContext.cs` com Fluent API:
  - tabelas `users` e `password_reset_tokens`;
  - índice único em `users.email` e em `token_hash`;
  - as FKs `fk_user_campaign`, `fk_user_brand`, `fk_user_webhook` e `fk_user_password_reset_token`.
- [X] T010 [US1] [DOTNET] Gerar a migration `AddUsers` em `backend/Viralt.Infra/Migrations/` (`dotnet ef migrations add AddUsers --project Viralt.Infra --startup-project Viralt.API --output-dir Migrations`). Incluir um `migrationBuilder.Sql` **antes** das FKs, que apaga as campanhas, marcas e webhooks órfãos e seus dependentes (research R5).
- [X] T011 [US1] [DOTNET] Criar os repositórios genéricos em `backend/Viralt.Infra.Interfaces/` e `backend/Viralt.Infra/Repository/` (`UserRepository`, `PasswordResetTokenRepository`) e o `ITokenService`/`TokenService` em `backend/Viralt.Infra/AppServices/TokenService.cs`, que emite JWT HS256 com as claims `sub`, `email`, `name` e `jti`.
- [X] T012 [US1] [DOTNET] Criar `backend/Viralt.Domain/Services/AuthService.cs`:
  - register, login com `PasswordHasher<User>` e rehash;
  - `failed_login_count`/`lockout_until` (5 falhas → 15 min) e mensagem genérica;
  - me, update profile (e-mail único → conflito) e change-password;
  - forgot-password: token de 32 bytes, guardado só o SHA-256, validade de 1 h, invalida os anteriores, e-mail via `IMailerSendAppService` com link `{Frontend:BaseUrl}/account/reset-password?token=`;
  - reset-password (uso único).
- [X] T013 [US1] [DOTNET] Em `backend/Viralt.Application/Startup.cs`:
  - remover o bloco NAuth (`NAuthSetting`, `IUserClient`, `NAuthHandler`, `BasicAuthentication`);
  - registrar `JwtSettings`, com fail-fast para secret menor que 32 bytes, e `AddAuthentication(JwtBearerDefaults)` com `MapInboundClaims = false`;
  - registrar o rate limiter com a política `auth` (FixedWindow 10/min por IP), os services e os repositórios.

  Depois, remover o `PackageReference NAuth` de `Viralt.Application.csproj` e de `Viralt.API.csproj`.
- [X] T014 [US1] [DOTNET] Criar `backend/Viralt.API/Extensions/ClaimsPrincipalExtensions.cs` (`GetUserId()`) e `backend/Viralt.API/Controllers/AuthController.cs` com as 7 rotas de `contracts/auth-api.md`:
  - `[Authorize]` na classe;
  - `[AllowAnonymous]` e `[EnableRateLimiting("auth")]` nas rotas anônimas.

  Apagar `backend/Viralt.API/Controllers/UserController.cs`.
- [X] T015 [US1] [DOTNET] Trocar `_userClient.GetUserInSession` por `User.GetUserId()` em `CampaignController`, `CampaignEntryController`, `CampaignFieldController`, `PrizeController`, `WinnerController`, `ClientController` e `ImageController` (em `backend/Viralt.API/Controllers/`). Regras:
  - `[Authorize]` na classe;
  - o `userId` do insert vem sempre da claim.

  No `ImageController`, trocar `uploadImageUser` por um upload via `IImageAppService`, com prefixo `viralt/`, ou removê-lo se o frontend não usar.
- [X] T016 [US1] [DOTNET] Implementar o isolamento por dono (research R4):
  - nos services de domínio de Campaign, CampaignEntry, CampaignField, Prize, Winner, Client e Submission, em `backend/Viralt.Domain/Services/`, receber o `userId` e devolver "não encontrado" quando a campanha não pertencer a ele;
  - em `backend/Viralt.GraphQL/Admin/AdminQuery.cs`, filtrar `campaigns`, `campaignById`, `campaignBySlug`, `prizesByCampaign`, `winnersByCampaign`, `clientsByCampaign`, `clientById`, `campaignAnalytics` e `dashboardAnalytics` por `Campaign.UserId == claim sub`.
- [X] T017 [US1] [DOTNET] Ajustes de API para o cluster (R9), em `backend/Viralt.API/Startup.cs`:
  - `UseForwardedHeaders` (XForwardedFor | XForwardedProto);
  - `AddHealthChecks().AddDbContextCheck<ViraltContext>()` + `MapHealthChecks("/health")`;
  - `UseRateLimiter`;
  - `Database.Migrate()` quando `Database:MigrateOnStartup=true`;
  - CORS `AllowAnyOrigin` só em Development e `Cors:AllowedOrigins` nos demais ambientes.

### Configuração

- [X] T018 [P] [US1] [DEVOPS] Atualizar a configuração:
  - em `backend/Viralt.API/appsettings*.json`, remover a seção `NAuth` e adicionar `Jwt` (sem secret real), `Frontend:BaseUrl`, `Database:MigrateOnStartup` e `Cors:AllowedOrigins`;
  - em `docker-compose.yml` e `.env.example`, trocar `NAuth__*` por `Jwt__Secret` e `Frontend__BaseUrl`.

  Usar valores fictícios nos exemplos e não ler nem editar o `.env` real.

### Testes backend

- [X] T019 [P] [US1] [QA] Criar `backend/Viralt.Tests/Domain/Services/AuthServiceTests.cs`, cobrindo:
  - register com e-mail duplicado;
  - login com sucesso, com senha errada e com bloqueio após 5 falhas;
  - mensagem genérica;
  - change-password com a senha atual errada;
  - forgot (resposta igual para e-mail inexistente) e reset (expirado, usado, sucesso).

  Usar mocks de repositório, `IMailerSendAppService` e `TokenService`.
- [X] T020 [P] [US1] [QA] Criar `backend/Viralt.Tests/Infra/AppServices/TokenServiceTests.cs`: as claims `sub`, `email`, `name` e `jti`, `exp` igual a `ExpirationDays` e o fail-fast com secret curto.
- [X] T021 [P] [US1] [QA] Criar `backend/Viralt.Tests/Domain/Services/OwnershipTests.cs`. O organizador B deve receber "não encontrado" ao obter, atualizar, excluir e sortear numa campanha de A, e nos prizes, entries, fields, clients e winners dela (SC-005).

### Frontend

- [X] T022 [US1] [REACT] Seguindo `/react-architecture`, criar:
  - `frontend/src/types/auth.ts`;
  - `frontend/src/Services/authService.ts`, com fetch para as 7 rotas;
  - a reescrita de `frontend/src/Contexts/AuthContext.tsx` e `frontend/src/hooks/useAuth.ts`.

  A sessão fica em `localStorage` na chave `viralt:auth` (`{ token, expiresAt, user }`). Na inicialização, remover `login-with-metamask:auth` e descartar a sessão expirada.
- [X] T023 [US1] [REACT] Atualizar `frontend/src/Services/apiHelpers.ts` e `frontend/src/Services/graphqlClient.ts` para usar `Authorization: Bearer {token}`. Um 401 limpa a sessão e redireciona para `/account/login`. Remover a camada legada de auth:
  - `frontend/src/Contexts/Auth/`;
  - `frontend/src/Business/Impl/AuthBusiness.tsx`;
  - `frontend/src/DTO/Contexts/IAuthProvider.tsx`;
  - `frontend/src/Contexts/User/`;
  - `frontend/src/Infra/Impl/HttpClient.tsx` e as factories que só servem ao legado.

  Ajustar a cadeia de providers em `App.tsx`.
- [X] T024 [US1] [REACT] Reescrever as telas de conta sobre o `useAuth`:
  - `frontend/src/Pages/LoginPage`;
  - `UserPage`: cadastro em `/account/new-account` e perfil em `/account/edit-account`;
  - `PasswordPage`, que exige a senha atual;
  - `RecoveryPage`, que chama forgot-password e mostra a mensagem genérica.

  Atualizar também `Components/Header.tsx`: nome do usuário e logout.
- [X] T025 [US1] [REACT] Criar `frontend/src/Pages/ResetPasswordPage/index.tsx` e a rota `/account/reset-password`. A tela lê `?token=`, pede a nova senha com confirmação e trata o erro "Link inválido ou expirado". Os textos novos vão para `public/locales/{pt,en,es}`.
- [X] T026 [P] [US1] [REACT] Criar `frontend/src/test/authService.test.ts`, com fetch mockado, cobrindo:
  - o corpo do login e do register;
  - a gravação de `viralt:auth`;
  - o header Bearer;
  - a limpeza no 401;
  - a remoção da chave legada.

  Atualizar `routes.test.tsx` com a rota `/account/reset-password`.
- [X] T027 [US1] [MAIN] Validar o quickstart §2 completo: build e testes do backend e do frontend, e os greps de `NAuth`, `GetUserInSession`, `login-with-metamask` e `Basic ` vazios. Depois, remover o `TODO(AUTH-JWT)` da seção Transição em `.specify/memory/constitution.md` (PATCH 4.0.x, com o Sync Impact Report atualizado).

**Checkpoint**: a US1 está completa, testável e entregável no PR 3.

---

## Phase 4: User Story 2 - Link de indicação não expõe o participante (Priority: P1)

**Goal**: `?ref=` com o `referral_token` público. O `token` secreto não vale como indicação nem
dá acesso pelo código público.

**Independent Test**: quickstart §3 e `contracts/referral.md` §"Teste de contrato".

- [X] T028 [US2] [DOTNET] Implementar a busca por código público:
  - adicionar `GetByReferralToken(long campaignId, string referralToken)` em `backend/Viralt.Infra/Repository/ClientRepository.cs` (interface genérica em `Viralt.Infra.Interfaces`) e em `backend/Viralt.Domain/Services/ClientService.cs`;
  - em `backend/Viralt.API/Controllers/PublicController.cs`, `register` passa a usar esse método, filtrando pela campanha, em vez de `GetByToken`;
  - um código inválido não dá erro nem crédito de indicação.
- [X] T029 [US2] [DOTNET] Gerar a migration `ReferralTokenUnique` em `backend/Viralt.Infra/Migrations/`:
  - preencher `clients.referral_token` nulo com um código aleatório de 12 a 20 caracteres;
  - tornar a coluna NOT NULL;
  - criar o índice único `ix_clients_campaign_referral` em (`campaign_id`, `referral_token`), mapeado no `ViraltContext`.

  Garantir que `ClientService.GenerateReferralToken` gera códigos únicos por campanha.
- [X] T030 [P] [US2] [QA] Criar `backend/Viralt.Tests/Domain/Services/ReferralTests.cs`, cobrindo:
  - o `referralToken` de A credita indicação a A;
  - o `token` secreto de A não credita;
  - um código de outra campanha não credita;
  - `complete-entry` e `myEntries` com o `referralToken` de A não retornam dados (SC-004).
- [X] T031 [US2] [REACT] Em `frontend/src/Components/CampaignJoinForm/index.tsx`, `frontend/src/Pages/PublicCampaignPage/index.tsx` e `frontend/src/Pages/WidgetPage/index.tsx`, montar o link `?ref=` com o `referralLink`/`referralToken` da resposta do `register`, e nunca com o `token` secreto. Persistir o código público junto com o token em `localStorage` para mostrar o link após o reload. Ajustar `frontend/src/test/publicService.test.ts`.
- [X] T032 [US2] [MAIN] Validar o quickstart §3.

**Checkpoint**: a US2 está completa e entregável no PR 2, independente da US1.

---

## Phase 5: User Story 3 - Deploy preparado para o cluster Kubernetes (Priority: P2)

**Goal**: manifestos e pipeline da skill `k8s-deploy` prontos e validados. O deploy SSH sai.

**Independent Test**: quickstart §6, offline. O §7, no cluster, só com o ok do usuário.

**Depende de**: T017 (`/health`, forwarded headers e migrate) e T018 (configuração `Jwt`).

- [X] T033 [US3] [DEVOPS] Seguindo `/k8s-deploy`, gerar `deploy/k8s/README.md`, `deploy/k8s/bootstrap/{namespace.yaml,deployer-rbac.yaml,make-kubeconfig.sh}` e `deploy/k8s/viralt/{kustomization,api-configmap,api-deployment,api-service,web-deployment,web-service,ingress}.yaml`, com estes valores:
  - `APP=viralt`, `PREFIX=VIRALT`, `OWNER=emaginebr`, `DOMAIN=viralt.emagine.com.br`;
  - sem `ingress-stream.yaml`;
  - Ingress `/api` e `/graphql` → API, e `/` → web, conforme `contracts/k8s-deploy.md`.
- [X] T034 [US3] [DEVOPS] Preencher o ConfigMap `viralt-api-env` (`deploy/k8s/viralt/api-configmap.yaml`) com a configuração não secreta de `data-model.md` §6:
  - `Jwt__ExpirationDays`, `Frontend__BaseUrl`, `Database__MigrateOnStartup=true` e `Cors__AllowedOrigins`;
  - as chaves não secretas de S3 e MailerSend;
  - `ASPNETCORE_ENVIRONMENT=Production`.
- [X] T035 [US3] [DEVOPS] Substituir `.github/workflows/deploy-prod.yml` pelo template da skill:
  - jobs `test` (dotnet test e `npm ci && npm test`), `build` (GHCR, imagem web com `VITE_API_URL=""`) e `deploy` (Secret `viralt-api-secrets` a partir dos secrets `VIRALT_*`, `kubectl apply -k`, `rollout status` e `rollout undo` na falha);
  - environment `production`.
- [X] T036 [P] [US3] [DEVOPS] Ajustar os arquivos de build:
  - em `frontend/nginx.conf`, adicionar `location = /healthz` (200) e `location /graphql` com proxy para o compose local;
  - em `backend/Dockerfile`, conferir `USER app` (UID 1654) e a porta 8080;
  - em `frontend/Dockerfile`, conferir o usuário não root e a porta.
- [X] T037 [US3] [DEVOPS] Remover `docker-compose-prod.yml`, `.env.prod.example` e `nginx/`, se for exclusivo do prod (verificar as referências antes). Adicionar `.gitattributes` (`*.sh text eol=lf`) e incluir `*.kubeconfig`/`kubeconfig*` no `.gitignore`.
- [X] T038 [US3] [DEVOPS] Fazer a validação offline (quickstart §6) e registrar a saída em `specs/004-constitution-transition/baseline.md`:
  - `kubectl kustomize deploy/k8s/viralt`;
  - `bash -n` no script;
  - grep de placeholders;
  - build das duas imagens no WSL2;
  - `GET /health` e `GET /healthz` com 200, numa API com banco vazio e `MigrateOnStartup=true`.
- [ ] T039 [US3] [MAIN] Perguntar ao usuário se deve fazer o bootstrap no cluster (quickstart §7), porque altera o cluster compartilhado. Se a resposta for sim, delegar ao `devops-engineer`. Depois, remover o `TODO(DEPLOY-K8S)` da seção Transição em `.specify/memory/constitution.md` (PATCH).

**Checkpoint**: a US3 está completa e entregável no PR 4.

---

## Phase 6: User Story 4 - Painel do organizador acessível (Priority: P3)

**Goal**: WCAG 2.1 AA em todas as telas do painel que restaram, com dados reais.

**Independent Test**: quickstart §5. O axe deve dar 0 violações A/AA a 375 px e a 1280 px, e o
roteiro só por teclado deve chegar a 100% dos fluxos.

**Depende de**: Phase 2 (telas legadas removidas) e US1 (login real, necessário para auditar com
sessão).

- [X] T040 [US4] [DOTNET] Criar o seed de desenvolvimento em `backend/Viralt.API/` com um comando ou endpoint protegido. Ele deve rodar **só** quando `ASPNETCORE_ENVIRONMENT=Development` e criar:
  - uma conta de teste;
  - uma campanha publicada com 2 prêmios e 3 ações;
  - 3 participantes, 1 envio e 1 ganhador.
- [X] T041 [US4] [MAIN] Rodar o harness axe (puppeteer-core + axe-core, scratchpad da 003, adaptado para fazer login) a 375 px e a 1280 px, com a API local e o seed, nestas telas:
  - CampaignSearch, CampaignBuilder (criação e edição), CampaignDetail;
  - ParticipantList, SubmissionModeration, WinnerSelection, Dashboard;
  - Login, UserPage (cadastro e edição), Password, Recovery e ResetPassword.

  Registrar as violações em `specs/004-constitution-transition/a11y.md`.
- [X] T042 [US4] [REACT] Corrigir as violações listadas em `a11y.md` nas páginas de `frontend/src/Pages/` e nos componentes de `frontend/src/Components/ui/`: rótulos, contraste, foco, cabeçalhos de tabela, `aria-live` dos status e ordem de foco. Se uma correção exigir mudar um token ou especificação, acionar a T043.
- [X] T043 [P] [US4] [UX] Se necessário, ajustar tokens e especificações em `docs/design/{tokens.md,theme.css,components.md}`, mantendo a tabela de contraste AA. O `react-developer` replica o resultado em `frontend/src/styles/theme.css`.
- [X] T044 [US4] [MAIN] Executar o roteiro só por teclado do FR-020: criar a campanha, adicionar 2 prêmios, publicar, moderar o envio e sortear o ganhador. Rodar o axe de novo até chegar a 0 violações e registrar o resultado final em `a11y.md`.
- [X] T045 [US4] [MAIN] Remover o `TODO(A11Y)` da seção Transição em `.specify/memory/constitution.md` (PATCH).

**Checkpoint**: a US4 está completa e entregável no PR 5.

---

## Phase 7: User Story 5 - Idiomas e identidade consistentes (Priority: P3)

**Goal**: só pt, en e es, e o pacote chamado `viralt`.

**Independent Test**: quickstart §4.

- [X] T046 [P] [US5] [REACT] Remover os idiomas não suportados:
  - apagar `frontend/public/locales/fr/` e tirar `fr` de `frontend/src/Components/LanguageSelect/`;
  - em `frontend/src/i18n.tsx`, definir `supportedLngs: ['pt','en','es']`, `fallbackLng: 'pt'` e `nonExplicitSupportedLngs: true`, para que um idioma salvo ou do navegador fora da lista caia em pt;
  - adicionar um teste em `frontend/src/test/` cobrindo o caso de `i18nextLng='fr'`.
- [X] T047 [P] [US5] [REACT] Em `frontend/package.json`, trocar `"name"` para `viralt` e regenerar o `frontend/package-lock.json`. A sessão principal roda `npm install`. Depois, remover os restos de "MonexUp" em `frontend/` (grep `-i monexup`): títulos, metadados e textos.
- [X] T048 [US5] [MAIN] Validar o quickstart §4 e rodar `npm ci && npm run build && npm test`.

**Checkpoint**: a US5 está completa. Ela pode ir no PR 1, junto com a Phase 2.

---

## Phase 8: Polish & Cross-Cutting

- [X] T049 [P] [ANALYST] Atualizar `README.md` (raiz) e `frontend/README.md`: a autenticação nova (cadastro, login, reset e `Jwt__Secret`), o deploy no cluster (`deploy/k8s/README.md`), o fim do deploy SSH e os idiomas pt, en e es.
- [X] T050 [P] [MAIN] Atualizar o `CLAUDE.md`, removendo NAuth, `Basic token`, as variáveis `NAuth__*`, as telas e providers legados e o deploy SSH. Documentar `Jwt__*`, `api/auth`, `deploy/k8s/`, a chave `viralt:auth` e a cadeia de providers nova.
- [X] T051 [MAIN] Conferência final: nenhum TODO restante na seção Transição (ou só os não entregues, com justificativa), SC-001 a SC-010 verificados e registrados em `baseline.md`, e `dotnet test` e `npm test` verdes.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: não depende de nada.
- **Foundational (Phase 2)**: depende do Setup e bloqueia US1 (frontend) e US4.
- **US2 (Phase 4)**: depende só do Setup. Pode começar logo depois da Phase 1.
- **US5 (Phase 7)**: depende só do Setup. Pode ir junto com a Phase 2 (PR 1).
- **US1 (Phase 3)**: depende da Phase 2 no frontend. O backend (T008 a T017) pode começar após o Setup.
- **US3 (Phase 5)**: depende de T017 e T018, da US1.
- **US4 (Phase 6)**: depende da Phase 2 e da US1.
- **Polish (Phase 8)**: depende de todas as histórias entregues.

### Ordem sugerida de PRs (research R13)

1. Phase 2 + US5.
2. US2.
3. US1.
4. US3.
5. US4.
6. Polish, que pode ir junto com o último PR.

### Within Each User Story

- **Backend**: DTO, depois Model e Context, depois a migration, depois Repository, depois Service, depois Controller e GraphQL.
- **Testes**: os do `qa-developer` rodam depois do service correspondente, porque o agente só escreve testes.
- **Frontend**: começa depois que o contrato do backend estiver implementado.

### Parallel Opportunities

- **Logo após o Setup**:
  - T003 a T006 (React, telas legadas), T008 a T012 (DotNet, auth) e T028 e T029 (DotNet, indicação) rodam em paralelo por agente. O mesmo agente faz uma tarefa de cada vez.
  - T046 e T047 (US5) ficam com o React, depois da Phase 2 ou intercaladas com ela.
- **Na US1**: T018 (DevOps) em paralelo com T013 a T017; T019 a T021 (QA) em paralelo entre si; T026 em paralelo com T024 e T025.
- **Na US3**: T036 em paralelo com T033 a T035.
- **Na US4**: T043 (UX) em paralelo com T042, quando houver ajuste de token.

---

## Parallel Example: User Story 1

```text
dotnet-developer: T013 Startup (JWT, rate limit) → T014 AuthController → T015 controllers → T016 isolamento
devops-engineer:  T018 appsettings / docker-compose / .env.example        (em paralelo)
qa-developer:     T019 AuthServiceTests | T020 TokenServiceTests | T021 OwnershipTests   (após T012/T016)
react-developer:  T022 authService/AuthContext → T023 Bearer + remoção legado → T024 telas → T025 ResetPassword | T026 testes
```

---

## Implementation Strategy

### MVP First

1. Phase 1 e Phase 2, com a US5 no PR 1: tira o código morto e os desvios triviais.
2. US2 no PR 2: fecha a falha de segurança ativa com o menor diff.
3. US1 no PR 3: o MVP da transição. O NAuth sai, e o isolamento por dono passa a valer.
4. **STOP and VALIDATE**: quickstart §2 e §3. A partir daqui, o sistema pode ser lançado com
   segurança, faltando só o deploy.

### Incremental Delivery

5. US3 no PR 4: o deploy fica pronto, e o bootstrap no cluster só acontece com o ok do usuário.
6. US4 no PR 5: acessibilidade do painel.
7. Polish: documentação e conferência final.

Cada PR remove da constitution o TODO correspondente (PATCH), e os commits usam o prefixo `fix:`.

---

## Notes

- A sessão principal não edita `backend/`, `frontend/`, `deploy/` nem `.github/`. Ela delega ao
  agente responsável.
- Nunca ler, editar nem imprimir os `.env` reais, nem o kubeconfig de admin.
- Docker só no WSL2: `wsl.exe -d Ubuntu -- bash <script>`.
- Qualquer ação contra o cluster `do-nyc2-emagine-k8s`, exceto leitura, exige confirmação do
  usuário.
- Com `strictNullChecks` desligado, funções que retornam `null` precisam de tipo explícito
  (TS7011), e `null` em literal de objeto precisa de cast (TS7018).
