# Tasks: Times, acesso compartilhado às marcas e e-mail confirmado obrigatório

**Input**: Design documents from `/specs/016-teams/`
**Prerequisites**: plan.md, spec.md, research.md (R1–R10), data-model.md, contracts/ (api-team.md, access-matrix.md, mcp-tools.md, ui.md), quickstart.md

**Tests**: incluídos (padrão do projeto; `RouteCoverageTests`; SC-002 exige teste de cada escrita sem permissão).

**Agentes**: `(ux-designer)` → `docs/design/`; `(dotnet-developer)` → `backend/` código; `(qa-developer)` → `backend/Viralt.Tests`, `backend/Viralt.Mcp.Tests`; `(react-developer)` → `frontend/`; `(analyst)` → `docs/`; sessão principal → `CLAUDE.md`. Tarefas sem agente explícito: backend = dotnet-developer, frontend = react-developer.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: paralelizável (arquivos diferentes, sem dependência pendente)
- **[Story]**: US1 convites (P1), US2 leitura do time (P1), US3 gravação por marca (P1), US4 e-mail confirmado obrigatório (P1)

---

## Phase 1: Setup (Design)

- [X] T001 (ux-designer) Especificar em `docs/design/teams.md`, seguindo `specs/016-teams/contracts/ui.md`: página `/team` (cabeçalho com contagem, modais "Convidar por e-mail" e "Gerar link" com resultado copiável mostrado uma vez, tabela de membros com matriz de permissões marca × "Pode editar", tabela de convites, seção "Times de que você participa"), página pública `/invite/:token` (estados válido/expirado/revogado/aceito, sem sessão, sem confirmação, erros), página `/account/confirm-email`, selo "Time de {dono}" em listas de marcas/campanhas, filtro "Time" na lista de campanhas, aviso de "acesso de leitura" e regras de ocultar ações por `access`, item "Time" no `PANEL_NAV`; tokens do tema e WCAG AA

---

## Phase 2: Foundational (Blocking Prerequisites)

- [X] T002 Criar modelos `backend/Viralt.Domain/Models/TeamMember.cs`, `BrandWritePermission.cs`, `TeamInvite.cs` e `Campaign.CreatedByUserId`; mapear em `backend/Viralt.Infra/Context/ViraltContext.cs` conforme `specs/016-teams/data-model.md` (tabelas, colunas, índices únicos incluindo o parcial de convite pendente por e-mail, FKs `ClientSetNull` nomeadas) e gerar a migration `Teams` (`dotnet ef migrations add Teams --project Viralt.Infra --startup-project Viralt.API --output-dir Migrations`)
- [X] T003 [P] DTOs em `backend/Viralt.DTO/Team/` (TeamInfo, TeamMemberInfo, TeamInviteInfo, MembershipInfo, InviteEmailInput, InviteLinkInput, InviteLinkResult, SetPermissionsInput, InvitePreviewInfo, AcceptInviteInput, TeamCodes) e `backend/Viralt.DTO/Access/` (AccessInfo `{role, canWrite, canViewPersonalData}`, OwnerInfo `{userId, name}`, AccessCodes `ACCESS_WRITE_REQUIRED`, `ACCESS_OWNER_REQUIRED`), `backend/Viralt.DTO/Settings/TeamSettings.cs` (`MaxMembers` 20, `EmailInviteDays` 7, `MaxEmailInvitesPerDay` 30, `LinkInviteMaxDays` 30), JSON camelCase conforme `contracts/api-team.md`
- [X] T004 [P] Repositórios genéricos (interfaces em `backend/Viralt.Infra.Interfaces/Repository/`, implementações em `backend/Viralt.Infra/Repository/`): `TeamMemberRepository` (por dono, por membro, existe vínculo, contar, remover com permissões), `BrandWritePermissionRepository` (por membro+dono, existe (marca, membro), substituir lista, apagar por marca/membro), `TeamInviteRepository` (por hash, por dono, pendente por e-mail, contar e-mails enviados hoje); registrar no DI em `backend/Viralt.Application/Startup.cs` com `TeamSettings` (`Teams` section)
- [X] T005 Implementar `IAccessService`/`AccessService` em `backend/Viralt.Domain/Services/AccessService.cs` (research R2): `GetBrandRole(brandId, userId)`, `RequireBrand(brandId, userId, level)` e `RequireCampaign(campaignId, userId, level)` com níveis `Read | Write | PersonalData | Owner` (sem acesso → `NotFoundException` com o código atual da entidade; leitura sem gravação → `ForbiddenException(ACCESS_WRITE_REQUIRED)`; não dono em Owner → `ForbiddenException(ACCESS_OWNER_REQUIRED)`), `ReadableOwnerIds(userId)` (próprio + donos dos times de que é membro, calculado uma vez por requisição), `ToAccessInfo(role)`; registrar no DI
- [X] T006 (qa-developer) Testes de `AccessService` em `backend/Viralt.Tests/Domain/Services/AccessServiceTests.cs`: dono/writer/reader/none por marca e campanha; permissão sem vínculo ativo não vale; `ReadableOwnerIds`; códigos de erro por nível

**Checkpoint**: build + testes verdes; nenhuma regra antiga alterada ainda.

---

## Phase 3: User Story 4 - E-mail confirmado obrigatório (Priority: P1)

**Goal**: conta não confirmada só acessa perfil/confirmação, no painel, API, GraphQL admin e MCP.

**Independent Test**: quickstart §1.

- [X] T007 [US4] `backend/Viralt.API/Auth/RequireConfirmedEmailFilter.cs` (filtro MVC global registrado em `AddControllers(o => o.Filters.Add(...))` em `backend/Viralt.API/Startup.cs`) + `AllowUnconfirmedEmailAttribute.cs`: para ações autenticadas, consulta `users.email_confirmed_at` com cache `IMemoryCache` de 30 s por usuário (invalidado em `confirm-email`), responde 403 `{"code":"EMAIL_NOT_CONFIRMED","sucesso":false,"mensagem":"Confirme seu e-mail para continuar.","erros":[]}`; marcar `[AllowUnconfirmedEmail]` em `AuthController` `me` (GET/PUT), `change-password`, `resend-confirmation`, `confirm-email` e ações anônimas
- [X] T008 [US4] GraphQL admin: `backend/Viralt.GraphQL/Admin/AdminQuery.cs` passa a obter o escopo por `IAccessService.ReadableOwnerIds`, que lança erro GraphQL `EMAIL_NOT_CONFIRMED` para conta não confirmada (mesmo cache)
- [X] T009 [P] [US4] (qa-developer) Testes: filtro (bloqueia rota comum, libera as anotadas, PAT bloqueado igual), cache invalidado na confirmação, GraphQL admin bloqueado, `Viralt.Mcp.Tests` repassando o erro
- [X] T010 [US4] Frontend: página `frontend/src/Pages/ConfirmEmailRequiredPage/` (rota `/account/confirm-email`: reenviar, corrigir e-mail → `/account/edit-account`, sair, "Já confirmei" recarrega `/me`); `frontend/src/Components/RequireAuth.tsx` redireciona `emailConfirmed === false` para ela (exceto ela e `/account/edit-account`); tratar 403 `EMAIL_NOT_CONFIRMED` em `Services/apiHelpers.ts` (recarregar perfil e redirecionar); remover/adaptar `EmailRequiredNotice` onde ficar redundante; i18n pt/en/es
- [X] T011 [P] [US4] Testes em `frontend/src/test/` (redirecionamento, página, rotas liberadas)

**Checkpoint**: US4 completa sozinha.

---

## Phase 4: User Story 1 - Convites para o time (Priority: P1)

**Goal**: dono convida por e-mail ou link; convidado aceita e vira membro; dono remove; membro sai.

**Independent Test**: quickstart §2.

- [X] T012 [US1] E-mail `team-invite` em `backend/Viralt.Infra/EmailTemplates/pt/team-invite.html` e `.txt` (dono, link `{Frontend:BaseUrl}/invite/{token}`, validade), `EmailTemplateIds.TEAM_INVITE`, sample em `Viralt.Infra/AppServices/EmailTemplateSamples.cs`, `SendTeamInviteAsync` em `IEmailNotificationService`/`EmailNotificationService`, linha no `EmailTemplates/README.md`
- [X] T013 [US1] `backend/Viralt.Domain/Services/TeamInviteService.cs` + validadores FluentValidation: criar convite por e-mail (normaliza, `CANNOT_INVITE_SELF`, `ALREADY_MEMBER`, `TEAM_FULL`, `TEAM_INVITE_LIMIT` 30/dia, substitui pendente do mesmo e-mail, token `vrt_inv_` + 32 bytes, guarda SHA-256 + prefixo, expira em 7 dias, envia e-mail sem quebrar em falha de envio), criar link (1–30 dias, `maxUses` 1–100 ou null, URL só na resposta), revogar, preview (estado efetivo, `emailHint` mascarado), aceitar (estado válido, e-mail confere para kind 1, `CANNOT_JOIN_OWN_TEAM`, `ALREADY_MEMBER`, `TEAM_FULL`, incrementa usos, marca aceito, cria `team_members`)
- [X] T014 [US1] `backend/Viralt.Domain/Services/TeamService.cs`: `GetTeam(ownerId)` (membros com `writeBrandIds`, convites, marcas, limites), `ListMemberships(userId)`, `RemoveMember(ownerId, memberId)` (apaga permissões nas marcas do dono), `Leave(userId, ownerId)`
- [X] T015 [US1] Controllers `backend/Viralt.API/Controllers/TeamController.cs` (`GET api/Team`, `POST invite-email` com `[EmailRateLimit]`, `POST invite-link`, `DELETE invite/{id}`, `DELETE member/{memberUserId}`, `GET memberships`, `POST leave/{ownerUserId}`) e `TeamInviteController.cs` (`GET {token}` anônimo com rate limit `auth` e `[AllowUnconfirmedEmail]`; `POST accept` com política `InteractiveSession`) conforme `contracts/api-team.md`
- [X] T016 [US1] MCP: `backend/Viralt.Mcp/Tools/TeamTools.cs` com `team_get`, `team_memberships_list`, `team_invite_email`, `team_invite_link_create`, `team_invite_revoke` (destrutiva), `team_member_remove` (destrutiva), `team_leave` (destrutiva); rotas em `Api/ApiRoutes.cs` e `Tools/ToolRouteMap.cs`; `POST api/TeamInvite/accept` em `Excluded` de `RouteCoverageTests`
- [X] T017 [P] [US1] (qa-developer) Testes: `TeamInviteServiceTests`, `TeamServiceTests`, controllers (códigos/HTTP), e-mail renderizado, MCP (`RouteCoverageTests` com as novas ferramentas e contagem, ferramentas de time)
- [X] T018 [P] [US1] Frontend arquitetura: `frontend/src/types/team.ts`, `Services/teamService.ts`, `Contexts/TeamContext.tsx` (+ `TeamProvider` na cadeia do `App.tsx` após `BrandProvider`), `hooks/useTeam.ts` (skill react-architecture)
- [X] T019 [US1] `frontend/src/Pages/TeamPage/` (rota `/team` em `RequireAuth`, item "Time" no `PANEL_NAV` de `Components/Header.tsx`): membros, convites, modais de convite por e-mail e link (copiar URL mostrada uma vez), remover/revogar com confirmação, "Times de que você participa" com "Sair do time"; i18n
- [X] T020 [US1] `frontend/src/Pages/InviteAcceptPage/` (rota pública `/invite/:token`): preview, entrar/criar conta com retorno (`?next=/invite/...`, e-mail sugerido), aceitar, erros; após aceitar → `/brands`; i18n
- [X] T021 [P] [US1] Testes em `frontend/src/test/` (TeamPage, InviteAcceptPage, teamService)

**Checkpoint**: US1 completa (convidar, aceitar, remover, sair) — membros ainda sem acesso às marcas até US2.

---

## Phase 5: User Story 2 - Leitura das marcas do time (Priority: P1)

**Goal**: membros leem marcas e campanhas do time; dados pessoais e escritas recusados.

**Independent Test**: quickstart §3.

- [X] T022 [US2] Reclassificar todas as verificações de posse pela matriz `specs/016-teams/contracts/access-matrix.md`: `backend/Viralt.Domain/Services/CampaignOwnership.cs` delega ao `IAccessService` com nível; atualizar chamadas em `CampaignService`, `CampaignEntryService` (`ListByCampaign` = PersonalData/Write por conter o código secreto), `PrizeService`, `CampaignFieldService`, `ClientService`, `EntryAnswerService`, `EntrySubmissionService`, `SubmissionService`, `WinnerService`, `NewsletterExportService`, `CampaignPerformanceService`; `BrandService.List/Get` usando `ReadableOwnerIds` (`count`/`max` só próprias)
- [X] T023 [US2] `CampaignService.Update`: preservar `UserId` do registro (nunca o do chamador); insert com `UserId` = dono da marca e `CreatedByUserId` = chamador; duplicate idem
- [X] T024 [US2] Expor `owner` e `access` em `BrandInfo`/`CampaignInfo` (REST) e em campanhas do GraphQL admin (type extension), e `createdByUserId`; GraphQL `campaigns`, `campaignById`, `campaignBySlug`, `prizesByCampaign`, `winnersByCampaign`, `clientsByCampaign`, `clientById`, `campaignAnalytics`, `dashboardAnalytics` escopados por `ReadableOwnerIds` em `backend/Viralt.GraphQL/Admin/AdminQuery.cs`; `userId` filtrável em `campaigns`
- [X] T025 [US2] MCP: descrições das ferramentas de marca/campanha/participantes mencionando times, `owner`/`access` e `ACCESS_WRITE_REQUIRED`; instruções do servidor atualizadas (`backend/Viralt.Mcp/`)
- [X] T026 [P] [US2] (qa-developer) Testes por linha da matriz para leitor (R permitido; W/P → 403 `ACCESS_WRITE_REQUIRED`; O → 403 `ACCESS_OWNER_REQUIRED`) e para usuário fora do time (404), em `backend/Viralt.Tests/` (serviços, controllers e GraphQL admin); `Update` não transfere o dono
- [X] T027 [US2] Frontend: types `access`/`owner` em `types/brand.ts`, `types/campaign.ts`; selo "Time de {dono}" em `Pages/BrandListPage` e `Pages/CampaignSearchPage`; filtro "Time" (por `userId`) na lista de campanhas (na URL, como os demais); páginas de marca e campanha ocultam ações sem `canWrite`, aviso de leitura; participantes sem colunas/ações de dados pessoais quando `!canViewPersonalData`; i18n
- [X] T028 [P] [US2] Testes em `frontend/src/test/` (selo, filtro Time, ações ocultas para leitor)

**Checkpoint**: US2 completa — membro lê tudo do time e não altera nada.

---

## Phase 6: User Story 3 - Gravação por marca (Priority: P1)

**Goal**: dono concede/retira gravação por marca; membro com gravação edita campanhas, dados pessoais e dados da marca.

**Independent Test**: quickstart §4.

- [X] T029 [US3] `TeamService.SetPermissions(ownerId, memberId, writeBrandIds)` (substitui; marcas precisam ser do dono → `BRAND_NOT_FOUND`) + `PUT api/Team/member/{memberUserId}/permissions` em `TeamController` + ferramenta MCP `team_member_set_permissions` (+ `ToolRouteMap`); excluir marca apaga permissões
- [X] T030 [US3] `BrandService.Update` com nível Write (membro com gravação edita nome/logo/site/e-mail/perfis); `Insert`/`Delete` só dono; troca de marca de campanha exige Write na origem e no destino
- [X] T031 [US3] Imagens: `POST api/image/campaign` aceita `brandId` (Write na marca → grava em `campaigns/{donoDaMarca}/`); `CampaignImageRules.ValidateIncoming` recebe o dono da marca/campanha em `CampaignService`, `PrizeService`, `BrandService`; ferramenta MCP `image_upload_campaign` com `brandId` opcional
- [X] T032 [P] [US3] (qa-developer) Testes: writer na marca A executa cada ação W/P da matriz e a campanha continua do dono; marca B continua leitura; retirar permissão / remover membro tem efeito imediato; upload com `brandId` grava na pasta do dono; writer não exclui marca nem gerencia time; MCP `team_member_set_permissions`
- [X] T033 [US3] Frontend: matriz de permissões na `TeamPage` salvando por membro; construtor: seletor de marca com marcas próprias + marcas com gravação agrupadas por dono, upload de imagens enviando `brandId`; formulário de marca de outro dono sem excluir; i18n
- [X] T034 [P] [US3] Testes em `frontend/src/test/` (matriz de permissões, seletor de marca agrupado, upload com `brandId`)

**Checkpoint**: todas as histórias completas.

---

## Phase 7: Polish & Cross-Cutting

- [X] T035 [P] (analyst) Docs: `docs/TIMES.pt-BR.md` (novo: time, convites, papéis, matriz, e-mail obrigatório, MCP), `docs/MARCAS.pt-BR.md`, `docs/MCP.pt-BR.md` (56 ferramentas), `docs/EMAILS.pt-BR.md` (`team-invite`, bloqueio por e-mail não confirmado), `README.md`
- [X] T036 [P] (devops-engineer) Variáveis opcionais `Teams__MaxMembers`, `Teams__EmailInviteDays`, `Teams__MaxEmailInvitesPerDay`, `Teams__LinkInviteMaxDays` em `docker-compose.yml`, `.env.example`, `deploy/k8s/viralt/` configmap (com os padrões)
- [X] T037 Sessão principal: `CLAUDE.md` (times, matriz, `IAccessService`, filtro de e-mail confirmado, MCP 56, `TeamProvider` na cadeia, rotas `/team`, `/invite/:token`, `/account/confirm-email`)
- [X] T038 Rodar `dotnet build Viralt.sln`, `dotnet test Viralt.Tests`, `dotnet test Viralt.Mcp.Tests`, `npm test`, `npm run build`
- [X] T039 Validação local do `quickstart.md` §1–§5 (backup do banco local antes da migration)

---

## Dependencies & Execution Order

- T001 → UI (T010, T019, T020, T027, T033).
- Foundational T002 → T003/T004 (paralelas) → T005 → T006.
- **US4** (T007–T011) depende só de T002–T005 (T008 usa `ReadableOwnerIds`).
- **US1** (T012–T021) depende de T002–T004; independente de US2/US3 no backend.
- **US2** (T022–T028) depende de T005 e de existir membro (US1) para validar.
- **US3** (T029–T034) depende de US2 (matriz aplicada).
- Mesmo arquivo: `AdminQuery.cs` (T008, T024), `TeamController.cs` (T015, T029), `CampaignService.cs` (T022, T023, T030, T031), `ToolRouteMap.cs` (T016, T029) → sequenciar no mesmo agente.

### Parallel Opportunities

- `dotnet-developer` segue a ordem Foundational → US4 → US1 → US2 → US3 (backend), enquanto `react-developer` faz T018 e as páginas de US4/US1 a partir dos contratos e do design.
- `qa-developer` acompanha cada bloco de backend.

## Parallel Example: User Story 1

```text
dotnet-developer: T012 → T013 → T014 → T015 → T016
react-developer:  T018 → T019 + T020 (contrato api-team.md + docs/design/teams.md)
qa-developer:     T017 (após T016); react: T021
```

## Implementation Strategy

1. Design + Foundational.
2. **MVP**: US4 (e-mail obrigatório) + US1 (convites) — valor imediato e base de identidade.
3. US2 (leitura) — maior refatoração (matriz); validar com testes por linha da matriz.
4. US3 (gravação por marca) — completa o modelo.
5. Polish (docs, configs, CLAUDE.md, validação local); deploy só com pedido do usuário.
