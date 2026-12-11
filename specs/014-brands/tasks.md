# Tasks: Marcas (brands)

**Input**: Design documents from `specs/014-brands/` (plan.md, spec.md, research.md, data-model.md,
contracts/, quickstart.md)

**Tests**: incluídos — a constitution exige testes pelo `qa-developer` e o MCP tem
`RouteCoverageTests`.

**Agentes**: `[BE]` dotnet-developer (`backend/`), `[FE]` react-developer (`frontend/`), `[UX]`
ux-designer (`docs/design/`), `[QA]` qa-developer (testes em `backend/` e `frontend/src/test/`),
`[OPS]` devops-engineer, `[DOC]` analyst. Referências R1–R11 = `research.md`.

## Format: `[ID] [P?] [Story] Description`

---

## Phase 1: Setup

- [X] T001 [P] [UX] Especificar o design em `docs/design/brands.md`: item "Marcas" no menu (grupo Campanhas, ícone `faBuilding`), lista de marcas (cartões com logo, nome, nº de campanhas, uso "X de 10", estado vazio, limite atingido), formulário (nome, logo upload, site, e-mail de contato + "mostrar na página", perfis por rede com seletor de rede, links extras com rótulo até 10, erros `BRAND_PROFILE_IN_USE` listando campanhas), seletor de marca no passo básico do construtor (obrigatório, estado sem marcas com atalho), aparência mostrando o logo da marca, campo de tarefa "Perfil da marca" × "Link de conteúdo", e bloco da marca na página pública/widget (logo, nome, site, ícones das redes, e-mail opcional), seguindo `docs/design/components.md` e WCAG AA
- [X] T002 [P] [OPS] Adicionar `Brands__MaxPerUser` (padrão `10`, opcional) em `deploy/k8s/viralt/configmap*.yaml`, `docker-compose.yml` e `.env.example`; `appsettings.json` com seção `"Brands": { "MaxPerUser": 10 }`

---

## Phase 2: Foundational (bloqueia todas as histórias)

- [X] T003 [BE] Criar DTOs em `backend/Viralt.DTO/Brand/`: mover `BrandInfo` de `Viralt.DTO/Campaign/BrandInfo.cs` e redefinir conforme `contracts/api-brands.md` (`BrandInfo` com `logoImageUrl`, `websiteUrl`, `contactEmail`, `showContactEmail`, `profiles`, `campaignCount`, `updatedAt`; `BrandSaveInfo` sem `userId`/`createdAt`; `BrandProfileInfo {network,url,label}`; `BrandListResult {brands,count,max}`; `BrandResult`; `BrandNetworkInfo`), todos com `[JsonPropertyName]` camelCase
- [X] T004 [P] [BE] Criar `backend/Viralt.DTO/Brand/BrandNetwork.cs` (enum 1–27 da tabela R2 + `Link = 99`) e `BrandNetworks.cs` (mapa rede → domínios, tipos de tarefa, `ContentUrlHasProfile`; `NetworkForEntryType(EntryActionType)`; conjunto de tipos sem rede de R3)
- [X] T005 [P] [BE] Criar `backend/Viralt.DTO/Brand/BrandCodes.cs` (`BRAND_REQUIRED`, `BRAND_NOT_FOUND`, `BRAND_LIMIT_REACHED`, `BRAND_HAS_CAMPAIGNS`, `BRAND_CHANGE_NOT_ALLOWED`, `BRAND_PROFILE_MISSING`, `BRAND_PROFILE_IN_USE`, `URL_NOT_FROM_BRAND`, `INVALID_BRAND_PROFILE`) e `backend/Viralt.DTO/Settings/BrandSettings.cs` (`SECTION = "Brands"`, `MaxPerUser = 10`), registrando `Configure<BrandSettings>` em `backend/Viralt.Application/Startup.cs` como `McpSettings`
- [X] T006 [BE] Ampliar `backend/Viralt.Domain/Models/Brand.cs` (`WebsiteUrl`, `ContactEmail`, `ShowContactEmail`, `UpdatedAt`, coleção `Profiles`), criar `backend/Viralt.Domain/Models/BrandProfile.cs` e adicionar `UseBrandProfile` em `backend/Viralt.Domain/Models/CampaignEntry.cs`
- [X] T007 [BE] Mapear em `backend/Viralt.Infra/Context/ViraltContext.cs`: novas colunas de `brands` (`website_url` 500, `contact_email` 260, `show_contact_email` default false, `updated_at`), índice único `ux_brands_user_slug`, tabela `brand_profiles` (PK `brand_profiles_pkey`, FK `fk_brand_profile` ClientSetNull, índice único parcial `ux_brand_profiles_brand_network` com `HasFilter("network <> 99")`), `campaign_entries.use_brand_profile` default false
- [X] T008 [BE] Gerar a migration `Brands` em `backend/Viralt.Infra/Migrations/` (`dotnet ef migrations add Brands --project Viralt.Infra --startup-project Viralt.API --output-dir Migrations`) e acrescentar o SQL de dados de R10: deduplicar slugs existentes antes do índice único; criar marca por usuário com campanhas sem marca (`name = users.name` ou "Minha marca", slug, logo da campanha mais recente com logo); perfil Instagram (rede 1) a partir da tarefa 2/52 mais recente; `campaigns.brand_id`; tarefas 2/52 iguais ao perfil → `use_brand_profile = true` e `target_url = NULL`
- [X] T009 [BE] Repositórios: ampliar `backend/Viralt.Infra/Repository/BrandRepository.cs` e `backend/Viralt.Infra.Interfaces/Repository/IBrandRepository.cs` (genérico `<TModel>`: `ListByUser`, `GetByIdAndUser`, `CountByUser`, `CountCampaigns`, `SlugExists(userId, slug)`, carregar perfis), criar `BrandProfileRepository`/`IBrandProfileRepository` (listar por marca, substituir lista) e registrar no DI em `backend/Viralt.Application/Startup.cs`
- [X] T010 [BE] Criar `backend/Viralt.Domain/Services/BrandUrlRules.cs`: normalização (host minúsculo sem `www.`/`m.`, sem barra final, Instagram via `InstagramUrl`), `IsUrlOfNetwork(url, network)`, `BelongsToBrand(entryType, url, brand)` conforme R3 (perfil como prefixo quando `ContentUrlHasProfile`; senão host da rede + marca com perfil; tipos sem rede → host/subdomínio do site ou prefixo de um link 99) e `ResolveProfileUrl(entryType, brand)` (rede do tipo → perfil; tipo 1 → `WebsiteUrl`)
- [X] T011 [QA] Testes de `BrandUrlRules` em `backend/Viralt.Tests/Domain/Services/BrandUrlRulesTests.cs` cobrindo todas as linhas da tabela R2 (aceita perfil/conteúdo da marca, recusa de outra conta, host diferente, subdomínio do site, link extra por prefixo, Instagram post/perfil)

**Checkpoint**: banco migrado, regras de URL testadas.

---

## Phase 3: User Story 1 — Cadastrar e gerenciar marcas (P1) 🎯 MVP

**Goal**: CRUD de marcas com dono, limite e perfis, acessível pelo item "Marcas" do painel.
**Independent Test**: criar, listar, editar e excluir marca pelo painel; 11ª marca recusada; outra conta não vê.

- [X] T012 [P] [US1] [BE] Criar `backend/Viralt.Domain/Validators/BrandValidator.cs` (FluentValidation, contrato em `contracts/api-brands.md`: nome 1–120, site http(s) ≤ 500, e-mail válido ≤ 260, rede conhecida, URL do domínio da rede via `BrandUrlRules`, um por rede exceto 99, até 10 links 99 com `label` 1–80)
- [X] T013 [US1] [BE] Reescrever `backend/Viralt.Domain/Services/BrandService.cs` e `backend/Viralt.Domain/Interfaces/Services/IBrandService.cs` com `userId` em todas as operações: `List` (com `campaignCount`, `count`, `max` de `BrandSettings`), `Get` (404 `BRAND_NOT_FOUND` se não for do dono), `Insert` (e-mail confirmado reaproveitando a checagem de `CampaignService.EnsureEmailConfirmed` — extrair para helper compartilhado; limite → `DomainValidationException` `BRAND_LIMIT_REACHED`; slug único por usuário; logo via `CampaignImageRules.ValidateIncoming`; perfis Instagram normalizados), `Update` (substitui perfis; remover perfil usado por tarefa → `ConflictException` `BRAND_PROFILE_IN_USE` com campanhas; troca de logo usa `CampaignImageCleanupService`), `Delete` (com campanhas → `ConflictException` `BRAND_HAS_CAMPAIGNS`; apaga perfis e limpa logo), `Networks()`; `MapToDto` resolvendo `logoImageUrl` por `IImageAppService`
- [X] T014 [US1] [BE] Incluir `brands.logo_image` em `CampaignRepository.IsImageReferenced` (`backend/Viralt.Infra/Repository/CampaignRepository.cs`) para a limpeza não apagar logos de marca
- [X] T015 [US1] [BE] Criar `backend/Viralt.API/Controllers/BrandController.cs` (`[Authorize]`, herda `ViraltControllerBase`, `HandleException`): `GET list`, `GET get/{id}`, `POST insert`, `POST update`, `DELETE delete/{id}`, `GET networks`, payload 409 `BRAND_PROFILE_IN_USE` com `campaigns: [{campaignId,title}]`
- [X] T016 [P] [US1] [QA] Testes em `backend/Viralt.Tests/Domain/Services/BrandServiceTests.cs` e `backend/Viralt.Tests/API/Controllers/BrandControllerTests.cs`: dono (404 para alheia), limite (10 e configurável), `EMAIL_NOT_CONFIRMED`, validações, perfis substituídos, `BRAND_PROFILE_IN_USE`, `BRAND_HAS_CAMPAIGNS`, slug único, logo de outra conta recusado
- [X] T017 [P] [US1] [FE] Criar `frontend/src/types/brand.ts`, `frontend/src/Services/brandService.ts` (`ApiError` com `code`), `frontend/src/Contexts/BrandContext.tsx`, `frontend/src/hooks/useBrand.ts` (skill `react-architecture`) e registrar `BrandProvider` em `frontend/src/App.tsx` (atualizar comentário da cadeia e `CLAUDE.md` depois)
- [X] T018 [US1] [FE] Criar `frontend/src/Pages/BrandListPage/` (rota `/brands`) conforme `docs/design/brands.md`: lista, uso "X de N", botão "Nova marca" desabilitado no limite com explicação, exclusão com `useConfirm` e tratamento de `BRAND_HAS_CAMPAIGNS`
- [X] T019 [US1] [FE] Criar `frontend/src/Pages/BrandFormPage/` (rotas `/brands/new` e `/brands/:id`): campos, upload de logo pelo `ImageContext` existente, perfis com seletor de rede (catálogo de `GET api/Brand/networks`), links extras, erros por campo com `aria-describedby`, `BRAND_LIMIT_REACHED`, `EMAIL_NOT_CONFIRMED` (aviso com reenvio, como em `EmailRequiredNotice`), `BRAND_PROFILE_IN_USE` listando campanhas com links
- [X] T020 [US1] [FE] Adicionar rotas em `frontend/src/App.tsx` (dentro de `RequireAuth`, prefixos do painel em `frontend/src/Components/Layout.tsx`) e o item "Marcas" em `PANEL_NAV` de `frontend/src/Components/Header.tsx`; textos em `frontend/public/locales/{pt,en,es}/translation.json`
- [X] T021 [P] [US1] [QA] Testes Vitest em `frontend/src/test/brands.test.tsx` (lista, limite, formulário, erros) e ajuste de `frontend/src/test/sidebarCollapse.test.tsx` e `routes.test.tsx` para o novo item/rotas

**Checkpoint**: marcas utilizáveis sozinhas (MVP).

---

## Phase 4: User Story 2 — Campanha vinculada a uma marca (P1)

**Goal**: toda campanha nova tem marca; página pública mostra os dados atuais da marca.
**Independent Test**: criar campanha na marca A, ver dados de A na página pública, mudar A e ver refletido.

- [X] T022 [US2] [BE] Em `backend/Viralt.Domain/Services/CampaignService.cs`: `Insert` exige `BrandId` (`DomainValidationException` `BRAND_REQUIRED`) do dono (`EnsureBrandOwned` existente); `Update` permite trocar marca só se nunca publicada e sem participantes (`ConflictException` `BRAND_CHANGE_NOT_ALLOWED`) e revalida tarefas `UseBrandProfile` contra a nova marca; `logoImage` deixa de ser gravado (legado preservado); `Duplicate` mantém a marca; leitura (`get/{id}`) inclui resumo `brand {brandId,name,logoImageUrl}` com `logoImageUrl` = marca ?? legado
- [X] T023 [US2] [BE] GraphQL público em `backend/Viralt.GraphQL/Public/Types/`: criar `BrandPublicType` (só `name`, `logoImageUrl`, `websiteUrl`, `contactEmail` condicionado a `showContactEmail`, `profiles {network url label}`; ignorar `userId`, `slug`, `customDomain`, `primaryColor`, datas, `campaigns`), expor `brand` em `CampaignPublicType` e mudar `logoImageUrl` (`CampaignImageExtension`) para marca ?? legado; no admin, `brandId` e `brand {brandId name logoImageUrl}` na lista de campanhas
- [X] T024 [US2] [BE] E-mails (R9): `reply_to` em `MailerInfo` (`backend/Viralt.DTO`) e em `backend/Viralt.Infra/AppServices/MailerSendAppService.cs`; em `backend/Viralt.Domain/Services/EmailNotificationService.cs` os e-mails de participante usam remetente "{brandName} via Viralt" (`noreply` da configuração) e `reply_to` = `contact_email` da marca; campo `brandName` nos templates `participant-confirm-email`, `participant-welcome`, `friend-invite`, `winner-notification` em `backend/Viralt.Infra/EmailTemplates/{pt,en,es}/` (html e txt)
- [X] T025 [US2] [BE] Atualizar `backend/Viralt.Domain/Services/DevSeedService.cs`: conta demo com marca "Demo" (site, Instagram) e campanha `demo` vinculada
- [X] T026 [P] [US2] [QA] Testes em `backend/Viralt.Tests/Domain/Services/CampaignBrandTests.cs` (`BRAND_REQUIRED`, marca alheia 404, troca permitida/recusada, duplicação mantém marca, logo marca ?? legado), GraphQL público sem campos privados da marca, e-mails com remetente/reply-to (`EmailFixture`), e ajuste dos testes existentes que criam campanhas sem marca
- [X] T027 [US2] [FE] Construtor (`frontend/src/Pages/CampaignBuilderPage/`): seletor obrigatório de marca no passo básico (estado sem marcas com atalho para `/brands/new`; troca desabilitada se publicada/com participantes), `AppearanceStep` mostra o logo da marca com atalho em vez do upload, `ReviewStep` mostra a marca; `brandId` enviado em insert/update; tratar `BRAND_REQUIRED`, `BRAND_CHANGE_NOT_ALLOWED`; `frontend/src/Services/campaignPreviewModel.ts` com dados da marca
- [X] T028 [US2] [FE] Página pública e widget: bloco da marca em `frontend/src/Components/CampaignPageView/` (logo, nome, site, ícones das redes, e-mail se exposto) e `Pages/WidgetPage`, `PublicCampaignPage`, `ConfirmParticipantEmailPage` usando `logoImageUrl` resolvido; tipos em `frontend/src/types/campaign.ts`; lista de campanhas mostra a marca
- [X] T029 [P] [US2] [QA] Testes Vitest: `frontend/src/test/campaignBrand.test.tsx` (seletor, estado sem marcas, erros) e ajuste de `builderLayout`, `campaignBuilderSteps`, `campaignBuilderHiddenFields` e testes da página pública

**Checkpoint**: US1 + US2 = regra de negócio completa (limite efetivo).

---

## Phase 5: User Story 3 — Tarefas usam os perfis da marca (P2)

**Goal**: tarefas de rede usam perfil da marca ou link de conteúdo que pertença à marca.
**Independent Test**: "Seguir no Instagram" sem URL usa o perfil; TikTok sem perfil recusado; link de outra conta recusado.

- [X] T030 [US3] [BE] Em `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs` e `backend/Viralt.Domain/Services/CampaignEntryService.cs`: campo `useBrandProfile` no DTO de tarefa (`backend/Viralt.DTO/Campaign/`); tipos 2/52 forçam `true`; com `true` → `target_url` nulo e marca precisa ter o perfil/site (`DomainValidationException` `BRAND_PROFILE_MISSING` com `network`); com `false` em tipo de link → `BrandUrlRules.BelongsToBrand` (`URL_NOT_FROM_BRAND`); tarefas legadas só validadas quando editadas
- [X] T031 [US3] [BE] Resolver `targetUrl` na leitura: `GET api/CampaignEntry/list/{campaignId}` (com `useBrandProfile`), GraphQL público das tarefas, `EntryCompletionService` (onde usar a URL) e widget, via `BrandUrlRules.ResolveProfileUrl`
- [X] T032 [P] [US3] [QA] Testes em `backend/Viralt.Tests/Domain/Services/EntryBrandProfileTests.cs`: perfil ausente, perfil resolvido e atualizado ao mudar a marca, conteúdo aceito/recusado por rede, 2/52 forçados, legado intocado, `BRAND_PROFILE_IN_USE` ao remover perfil usado
- [X] T033 [US3] [FE] Campos de tarefa: `frontend/src/Pages/CampaignBuilderPage/steps/EntryKindFields.tsx` e `InstagramFields.tsx` com escolha "Perfil da marca" (padrão; mostra a URL da marca ou aviso de perfil ausente com atalho) × "Link de conteúdo"; regras em `frontend/src/Services/entryActionCatalog.ts`, `entryMethodValidation.ts` e `formState.ts` (`useBrandProfile`), erros `BRAND_PROFILE_MISSING`/`URL_NOT_FROM_BRAND`; i18n pt/en/es
- [X] T034 [P] [US3] [QA] Testes Vitest em `frontend/src/test/entryBrandProfile.test.tsx` e ajuste dos testes de tarefas existentes

---

## Phase 6: User Story 4 — Marcas pelo MCP (P3)

**Goal**: mesmas operações e regras pelo MCP.
**Independent Test**: com token, listar/criar marca, criar campanha com `brandId`, limite recusado.

- [X] T035 [US4] [BE] Criar `backend/Viralt.Mcp/Tools/BrandTools.cs` (`brand_list`, `brand_get`, `brand_create`, `brand_update` com patch/mescla, `brand_delete` Destructive), entradas em `ToolInputs.cs`, rotas em `Api/ApiRoutes.cs`, `ToolRouteMap.cs` (5 tools + `GET api/Brand/networks` em `Excluded`), conforme `contracts/mcp-tools.md`
- [X] T036 [US4] [BE] Alterar `campaign_create` (`brandId` obrigatório), `campaign_update` (`brandId`), `entry_create`/`entry_update` (`useBrandProfile`) e consultas em `Api/GraphQLQueries.cs` (`brand`), descrições com os códigos novos e instruções do servidor MCP mencionando marcas e limite
- [X] T037 [P] [US4] [QA] Atualizar `backend/Viralt.Mcp.Tests` (`ContractTools` 47, `RouteCoverageTests`, testes de `BrandTools` e dos parâmetros novos)

---

## Phase 7: Polish & Cross-Cutting

- [X] T038 [P] [DOC] Criar `docs/MARCAS.pt-BR.md` (conceito, limite, perfis, regras de tarefa, migração, códigos de erro) e atualizar `docs/MCP.pt-BR.md` (47 tools), `docs/EMAILS.pt-BR.md` (remetente/reply-to da marca), `docs/METODOS_DE_PONTUAR.pt-BR.md` (perfil da marca × link de conteúdo), `docs/IMAGENS.pt-BR.md` (logo da marca), `docs/campanhas-exemplo/` (criar marca antes) e `README.md`
- [X] T039 Sessão principal: atualizar `CLAUDE.md` (marcas, `Brands__MaxPerUser`, `BrandProvider` na cadeia, 47 tools, regras de tarefa)
- [X] T040 [BE] Rodar `dotnet build Viralt.sln` e `dotnet test` (Viralt.Tests, Viralt.Mcp.Tests); `[FE]` `npm test` e `npm run build`
- [X] T041 [OPS] Validar `quickstart.md` no Docker local (WSL2) com uma cópia do banco anterior à feature (migração R10, SC-004) e depois deploy em produção pelo pipeline `deploy-prod.yml` com confirmação do usuário

---

## Dependencies & Execution Order

- Setup (T001, T002) em paralelo, sem bloqueio para o backend.
- Foundational T003 → T004/T005 [P] → T006 → T007 → T008 → T009 → T010 → T011. Bloqueia todas as histórias.
- US1 (T012–T021) depois da Foundational; frontend de US1 depende de T001 (design) e T015 (API).
- US2 (T022–T029) depende de US1 backend (marcas existem); T027/T028 dependem de T001.
- US3 (T030–T034) depende de US2 (campanha tem marca) e T010.
- US4 (T035–T037) depende das APIs de US1–US3.
- Polish no fim.

### Parallel Opportunities

- T001 ∥ T002 ∥ T003–T011 (design e config em paralelo ao backend de dados).
- Em US1: T012 ∥ T017 (validator ∥ types/service do frontend); T016 ∥ T018–T020.
- Em US2: T023 ∥ T024 ∥ T025 depois de T022; T026 ∥ T027/T028.
- Em US3: T032 ∥ T033.
- T037 ∥ T038.

## Implementation Strategy

1. **MVP** = Phase 1 + 2 + US1: marcas cadastráveis com limite (sem efeito ainda nas campanhas).
2. **Regra de negócio** = + US2: campanha exige marca, página pública usa a marca — é o que torna o
   limite efetivo; pode ir para produção aqui (migração R10 incluída).
3. **Fechamento da brecha** = + US3: tarefas presas aos perfis da marca.
4. **Paridade MCP** = + US4 (obrigatória antes do merge por causa do `RouteCoverageTests`, que falha
   assim que `BrandController` existir — por isso T035 pode ser antecipada para logo após T015).
