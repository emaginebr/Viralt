---
description: "Tarefas da feature 005: métodos de pontuar, construtor em 7 passos, preview e página pública mobile-first"
---

# Tasks: Métodos de pontuar, novo fluxo de criação e preview da campanha

**Input**: documentos de design em `specs/005-campaign-entry-methods/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md

**Tests**: incluídos. A constitution exige testes do `qa-developer` no backend, e o quickstart §5
lista os testes do frontend.

**Organization**: por user story (US1–US5 da spec). A etiqueta de agente indica quem executa:
- `[MAIN]`: sessão principal, só `specs/` e validações;
- `[UX]`: `ux-designer`;
- `[BE]`: `dotnet-developer`;
- `[QA]`: `qa-developer`;
- `[FE]`: `react-developer`;
- `[DOC]`: `analyst`.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: pode rodar em paralelo (arquivos diferentes, sem dependência pendente)
- **[Story]**: US1–US5

---

## Phase 1: Setup

- [X] T001 [MAIN] Registrar a linha de base em `specs/005-campaign-entry-methods/baseline.md`:
  - `dotnet build backend/Viralt.sln` e `dotnet test backend/Viralt.Tests` (quantos passam e quantos são pulados);
  - `npm run build` e `npm test` em `frontend/`.
- [X] T002 [P] [UX] Criar `docs/design/entry-methods.md` seguindo `contracts/builder-ui.md` e os tokens de `docs/design/theme.css`:
  - passo "Métodos de pontuar" (estado vazio, item do formulário, botões Subir/Descer/Remover, avisos);
  - modal "Escolher ação" (categorias, selo "Em breve");
  - `EntryMethodCard` com os 6 estados (`available`, `done`, `doneToday`, `locked`, `waitingMandatory`, `closed`), alvos ≥ 44 px;
  - preview (moldura de celular de 375 px, sticky em ≥ 1280 px; botão "Ver preview" e modal em tela cheia abaixo disso);
  - página pública em coluna única `max-w-xl` com a ordem das seções;
  - selo "Opcional" dos passos.

  Atualizar a tabela de status em `docs/design/components.md` §15.
- [X] T003 [P] [BE] Adicionar `FluentValidation` e `FluentValidation.DependencyInjectionExtensions` (11.x) a `backend/Viralt.Domain/Viralt.Domain.csproj` e `backend/Viralt.Application/Viralt.Application.csproj`, seguindo a skill `dotnet-fluent-validation`.

---

## Phase 2: Foundational (bloqueia todas as stories)

**Purpose**: modelo de dados corrigido, enum, GraphQL e tipos/catálogo do frontend.

- [X] T004 [BE] Criar o enum `EntryActionType` com os valores fixos de `data-model.md` §3 e a classe estática `EntryActionTypes` com `Enabled = { VisitPage }` e `IsEnabled(int)`, em `backend/Viralt.DTO/Campaign/EntryActionType.cs`.
- [X] T005 [BE] Em `backend/Viralt.Domain/Models/CampaignEntry.cs`, adicionar `int UnlockAfterPoints` e trocar `ClientEntry ClientEntry` por `ICollection<ClientEntry> ClientEntries`. Ajustar a navegação em `backend/Viralt.Domain/Models/ClientEntry.cs` (N:1) e `CompletedAt` para não anulável.
- [X] T006 [BE] Em `backend/Viralt.Infra/Context/ViraltContext.cs`:
  - `campaign_entries.unlock_after_points` integer default 0;
  - `client_entries` com PK `client_entry_id` identity (`client_entries_pkey`), `HasOne(Entry).WithMany(ClientEntries)` FK `fk_campaign_entry_client_entry` ClientSetNull, índice `ix_client_entries_client_entry` em `(client_id, entry_id)` e `completed_at` NOT NULL.
- [X] T007 [BE] Gerar as migrations `AddUnlockAfterPoints` e `ClientEntriesOneToMany` em `backend/Viralt.Infra/Migrations/` (`dotnet ef migrations add ... --project Viralt.Infra --startup-project Viralt.API --output-dir Migrations`). Editar a segunda para:
  1. remover a PK antiga;
  2. preencher `client_entry_id` nulo ou duplicado com uma sequência;
  3. criar a identity e a PK nova;
  4. preencher `completed_at` nulo com `now()` antes do NOT NULL.

  Validar `dotnet ef migrations script --idempotent`.
- [X] T008 [BE] Em `backend/Viralt.Infra/Repository/ClientEntryRepository.cs` (e na interface em `backend/Viralt.Infra.Interfaces/Repository/`):
  - `GetById`, `Update` e `Delete` por `client_entry_id`;
  - `ListByClient(long clientId)`;
  - `ListByClientAndEntry(long clientId, long entryId)`.
- [X] T009 [BE] Adicionar `UnlockAfterPoints` (`[JsonPropertyName("unlockAfterPoints")]`) a `backend/Viralt.DTO/Campaign/CampaignEntryDefinitionInfo.cs` e `CampaignEntryInfo.cs` e mapear em `MapToDto` / `MapToModel` de `backend/Viralt.Domain/Services/CampaignEntryService.cs`. No insert, preencher `Icon = "visit-page"` quando vazio e o tipo for VisitPage.
- [X] T010 [BE] Em `backend/Viralt.GraphQL/Types/CampaignEntryType.cs`:
  - ignorar `externalEntryId`, `externalProvider`, `entryValue`, `clientEntries` e `campaignEntryOptions`;
  - garantir `unlockAfterPoints` no schema;
  - conferir que admin `campaignById { campaignEntries }` continua funcionando e que `myEntries(token)` devolve todas as linhas do participante (`backend/Viralt.GraphQL/Public/PublicQuery.cs`).
- [X] T011 [BE] Ajustar `backend/Viralt.Domain/Services/DevSeedService.cs` para a campanha `demo` ter só tarefas VisitPage:
  - T1 obrigatória, 2 pts;
  - T2 diária, 1 pt;
  - T3 liberada após 4 pts, 5 pts.

  Todas com `targetUrl` válida.
- [X] T012 [QA] Testes 1:N de `ClientEntry` (dois participantes na mesma tarefa; duas linhas da mesma tarefa diária) com EFCore.InMemory em `backend/Viralt.Tests/Infra/Repository/ClientEntryRepositoryTests.cs`. Atualizar `backend/Viralt.Tests/Helpers/ReferralFixture.cs` para a nova navegação. Rodar `dotnet build` e `dotnet test`.
- [X] T013 [P] [FE] Criar `frontend/src/types/entryAction.ts` (`EntryActionDefinition`, `EntryActionCategory`) e `frontend/src/Services/entryActionCatalog.ts`:
  - os 49 tipos de `data-model.md` §3, com categoria, ícone FontAwesome, `key` i18n, `available` (só `visitPage`) e `extraFields`;
  - helpers `getEntryAction(type)` e `groupByCategory()`.
- [X] T014 [P] [FE] Atualizar `frontend/src/types/campaignEntry.ts`:
  - `EntryMethod` (admin: `entryId`, `campaignId`, `entryType`, `title`, `entries`, `daily`, `mandatory`, `unlockAfterPoints`, `sortOrder`, `targetUrl`, `icon`);
  - `EntryMethodData` (público), acrescentando `daily`, `mandatory`, `unlockAfterPoints` e `sortOrder`;
  - `EntryMethodFormItem` (`data-model.md` §5).
- [X] T015 [FE] Adicionar as chaves base `entryActions.<key>.name` / `defaultLabel` (49 ações) e `entryActions.categories.*` em `frontend/public/locales/{pt,en,es}/translation.json`.

**Checkpoint**: migrations aplicam num banco com dados do seed antigo; backend compila e todos os testes passam.

---

## Phase 3: User Story 1 - Configurar métodos de pontuar com "Visitar página" (P1) 🎯 MVP

**Goal**: o organizador adiciona, edita, remove e reordena tarefas VisitPage no construtor, e a API valida e exige ao menos uma tarefa para publicar.

**Independent Test**: criar uma campanha com duas tarefas (uma obrigatória e outra liberada após 5), publicar, reabrir em edição e ver as duas com todos os campos (quickstart §2).

### Backend

- [X] T016 [US1] [BE] Criar `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs` (FluentValidation) com as regras de `contracts/entry-methods-api.md` §1:
  - tipo habilitado;
  - `title` com 1 a 300 caracteres;
  - `entries` ≥ 1;
  - `unlockAfterPoints` ≥ 0;
  - não pode ser `mandatory` com desbloqueio > 0;
  - VisitPage com `targetUrl` absoluta http/https de até 500 caracteres.
- [X] T017 [US1] [BE] Usar o validador no `Insert` e no `Update` de `backend/Viralt.Domain/Services/CampaignEntryService.cs`. Em `backend/Viralt.API/Controllers/CampaignEntryController.cs`, devolver `400 { sucesso: false, erros: [...] }` em falha de validação. Registrar os validators em `backend/Viralt.Application/Startup.cs`.
- [X] T018 [US1] [BE] Em `backend/Viralt.Domain/Services/CampaignService.cs`, recusar a transição para publicada (insert ou update com `isPublished: true` numa campanha que não estava publicada) sem `campaign_entries`. Mensagem de `contracts/entry-methods-api.md` §2, devolvida como `400` por `backend/Viralt.API/Controllers/CampaignController.cs`.
- [X] T019 [P] [US1] [QA] Criar `backend/Viralt.Tests/Domain/Validators/CampaignEntryValidatorTests.cs`, cobrindo cada regra válida e inválida.
- [X] T020 [P] [US1] [QA] Criar `backend/Viralt.Tests/Domain/Services/CampaignPublishTests.cs`:
  - publicar sem tarefas → recusa;
  - com tarefa → ok;
  - campanha já publicada sem tarefas continua editável.

  Também estender `backend/Viralt.Tests/Domain/Services/OwnershipTests.cs` com `unlockAfterPoints`.

### Frontend

- [X] T021 [US1] [FE] Com a skill `react-architecture`, criar:
  - `frontend/src/Services/campaignEntryService.ts`: `insert`, `update`, `reorder` e `delete`, com `handleResponse` e `getHeaders(true)`;
  - `frontend/src/Contexts/CampaignEntryContext.tsx`;
  - `frontend/src/hooks/useCampaignEntry.ts`.

  Registrar o provider depois de `PrizeProvider` em `frontend/src/App.tsx` e atualizar a cadeia de providers em `CLAUDE.md`.
- [X] T022 [US1] [FE] Em `frontend/src/Services/campaignService.ts`, incluir `campaignEntries { entryId entryType title entries daily mandatory unlockAfterPoints sortOrder targetUrl icon }` na query de `getById` e mapear para `EntryMethod[]`.
- [X] T023 [P] [US1] [FE] Criar `frontend/src/Components/EntryActionPicker/index.tsx`: um modal (`Components/ui/Modal`) com as ações agrupadas por categoria a partir de `entryActionCatalog`. Itens indisponíveis ficam `aria-disabled` com o selo "Em breve", e o modal tem `onSelect(type)`. Seguir `docs/design/entry-methods.md`.
- [X] T024 [US1] [FE] Criar `frontend/src/Pages/CampaignBuilderPage/steps/EntriesStep.tsx` com:
  - estado vazio explicativo;
  - lista de `<fieldset>` com Rótulo, Pontos, URL, Diária, Obrigatória e "Liberar após N pontos" (desabilitado se obrigatória);
  - botões Subir, Descer e Remover com `aria-label`;
  - erros ligados ao campo (`aria-describedby`);
  - aviso de desbloqueio inalcançável;
  - validação local espelhando T016.

  Recebe `items` e `onChange` por props.
- [X] T025 [US1] [FE] Em `frontend/src/Pages/CampaignBuilderPage/index.tsx`:
  - adicionar o estado `entryMethods: EntryMethodFormItem[]`, carregado na edição a partir de `getById`;
  - inserir o passo `entries` logo depois de `basic`;
  - mudar o `handlePublish` para: insert da campanha com `isPublished: false` → tarefas (insert/update/delete das removidas e `reorder` na ordem da lista) → prêmios → `update` com `isPublished: true`;
  - mostrar erros da API com sonner.
- [X] T026 [US1] [FE] No passo Revisar de `frontend/src/Pages/CampaignBuilderPage/index.tsx`:
  - listar as tarefas com rótulo, pontos e selos;
  - pendência "Adicione ao menos um método de pontuar", com link para o passo, que desabilita Publicar.
- [X] T027 [US1] [FE] Adicionar as chaves `campaignBuilder.steps.entries` e `campaignBuilder.entries.*` (rótulos, ajuda, erros, avisos, botões) em `frontend/public/locales/{pt,en,es}/translation.json`.
- [X] T028 [P] [US1] [FE] Criar `frontend/src/test/entriesStep.test.tsx` cobrindo:
  - adicionar VisitPage pelo picker;
  - URL inválida bloqueia;
  - obrigatória desabilita o desbloqueio;
  - Subir/Descer reordena.

**Checkpoint**: US1 testável sozinha. Tarefas salvas e reabertas; a API recusa tipo indisponível e publicação sem tarefa.

---

## Phase 4: User Story 2 - Participante cumpre "Visitar página" e ganha pontos (P1)

**Goal**: na página pública, o participante cumpre tarefas com as regras de única, diária, obrigatória e desbloqueio garantidas pelo servidor.

**Independent Test**: quickstart §3 com a campanha `demo` do seed (T1, T2, T3).

### Backend

- [X] T029 [US2] [BE] Criar `backend/Viralt.DTO/Campaign/EntryCompletionResult.cs` (`sucesso`, `mensagem`, `code`, `entriesEarned`, `totalEntries`, `completedAt`, `pointsMissing`) e as constantes de código de `contracts/entry-methods-api.md` §4.
- [X] T030 [US2] [BE] Criar `backend/Viralt.Domain/Interfaces/Services/IEntryCompletionService.cs` e `backend/Viralt.Domain/Services/EntryCompletionService.cs`, aplicando as regras R5–R7 na ordem do contrato:
  - mesma campanha;
  - publicada e dentro de `StartTime`/`EndTime`;
  - tipo habilitado;
  - obrigatórias pendentes;
  - desbloqueio por `Client.TotalEntries`;
  - única ou diária por dia-calendário em `Campaign.Timezone` (`TimeZoneInfo.FindSystemTimeZoneById`, fallback `America/Sao_Paulo`), usando `DbClock`/`TimeProvider`.

  Gravar o `ClientEntry` (`EntriesEarned = Entries`) e somar `Client.TotalEntries` num único `SaveChanges`. Registrar em `backend/Viralt.Application/Startup.cs`.
- [X] T031 [US2] [BE] Em `backend/Viralt.API/Controllers/PublicController.cs`, fazer `CompleteEntry` delegar ao `IEntryCompletionService`, mantendo o `200` com `sucesso: false` e `code` nas recusas. Remover a lógica antiga do controller.
- [X] T032 [P] [US2] [QA] Criar `backend/Viralt.Tests/Domain/Services/EntryCompletionServiceTests.cs` com um caso para cada `code` do contrato. Incluir também:
  - sucesso e soma do total;
  - diária: no mesmo dia recusa; às 23:59 e às 00:01 locais (`America/Sao_Paulo`, `FixedTimeProvider`) aceita;
  - fuso inválido → fallback;
  - tarefa de outra campanha → `entry_not_found`;
  - dois participantes.
- [X] T033 [P] [US2] [QA] Atualizar `backend/Viralt.Tests/API/Controllers/PublicControllerTests.cs` para o `CompleteEntry` delegado (sucesso e recusa com `code`) e manter o caso do `referral_token` recusado.

### Frontend

- [X] T034 [US2] [FE] Em `frontend/src/Services/publicService.ts`:
  - mapear `daily`, `mandatory`, `unlockAfterPoints` e `sortOrder` em `toEntryMethod`;
  - pedir `unlockAfterPoints` na query;
  - `CompleteEntryResult` com `code`, `completedAt` e `pointsMissing`;
  - `getMyEntries` com várias linhas por tarefa (`completedAt`).

  Atualizar `frontend/src/test/publicService.test.ts`.
- [X] T035 [P] [US2] [FE] Criar `frontend/src/Services/entryMethodState.ts`, uma função pura que recebe tarefa, cumprimentos, total, se há obrigatórias pendentes, fuso e agora, e devolve o estado de `data-model.md` §6, mais `pointsMissing`. Criar `frontend/src/test/entryMethodState.test.ts` (cada estado; diária virando à meia-noite no fuso).
- [X] T036 [US2] [FE] Refazer `frontend/src/Components/EntryMethodCard/index.tsx`:
  - ícone pelo catálogo;
  - rótulo, "+N pontos" e selos Obrigatória/Diária;
  - botão de largura total ≥ 44 px, com texto e estado de `contracts/builder-ui.md` §3;
  - "Visitar página" chama `window.open(targetUrl, '_blank', 'noopener')` dentro do handler do clique antes de `onComplete`;
  - prop `mode: 'live' | 'preview'` (em preview o botão é inerte).
- [X] T037 [US2] [FE] Em `frontend/src/Pages/PublicCampaignPage/index.tsx`:
  - calcular o estado de cada tarefa com `entryMethodState` (concluída e concluída hoje a partir de `completedAt`);
  - visitante não inscrito → foco no formulário de inscrição com a dica;
  - recusa com `code` → toast localizado `entryMethod.errors.<code>`;
  - sucesso → "+N pontos" em `aria-live` e recarga dos cumprimentos.
- [X] T038 [US2] [FE] Adicionar as chaves `entryMethod.state.*` (singular e plural de "faltam N pontos"), `entryMethod.errors.*` e `entryMethod.joinFirst` em `frontend/public/locales/{pt,en,es}/translation.json`.

**Checkpoint**: US1 + US2 entregam o ciclo completo (MVP).

---

## Phase 5: User Story 3 - Novo fluxo de criação em 7 passos (P2)

**Goal**: construtor com Básicas → Métodos de pontuar → Prêmios → Login (opc.) → Aparência (opc.) → Configurações (opc.) → Revisar.

**Independent Test**: publicar uma campanha pulando Login, Aparência e Configurações (quickstart §2, linha 1).

- [X] T039 [US3] [FE] Dividir `frontend/src/Pages/CampaignBuilderPage/index.tsx` em `steps/BasicStep.tsx`, `steps/PrizesStep.tsx`, `steps/AppearanceStep.tsx`, `steps/SettingsStep.tsx` e `steps/ReviewStep.tsx`. O estado continua no `index.tsx` e desce por props/callbacks, sem mudança visual.
- [X] T040 [US3] [FE] Criar `frontend/src/Pages/CampaignBuilderPage/steps/LoginStep.tsx`, movendo para ele `nameRequired`, `emailRequired`, `phoneRequired` e `requireEmailVerification` (tirando-os de Básicas e Configurações). Padrão: nome e e-mail obrigatórios, sem verificação.
- [X] T041 [US3] [FE] Em `frontend/src/Pages/CampaignBuilderPage/index.tsx`, definir:
  - `TABS = ['basic','entries','prizes','login','appearance','settings','review']`;
  - selo "Opcional" (`Badge`) em login, appearance e settings;
  - "Próximo" nunca bloqueado pelos opcionais;
  - rótulos de status dos passos atualizados.
- [X] T042 [US3] [FE] Em `frontend/src/Pages/CampaignBuilderPage/steps/ReviewStep.tsx`:
  - um resumo por passo, cada um com o botão "Editar" que leva ao passo;
  - lista de pendências como links;
  - Publicar desabilitado enquanto houver pendência.
- [X] T043 [US3] [FE] Adicionar as chaves `campaignBuilder.steps.login`, `campaignBuilder.login.*`, `campaignBuilder.optional` e `campaignBuilder.review.*` novas em `frontend/public/locales/{pt,en,es}/translation.json`.
- [X] T044 [P] [US3] [FE] Criar `frontend/src/test/campaignBuilderSteps.test.tsx`: 7 passos na ordem, opcionais com selo, e Revisar com pendências quando faltam tarefas.

**Checkpoint**: US3 testável. O fluxo de 7 passos publica sem os opcionais.

---

## Phase 6: User Story 4 - Preview da página durante a criação (P2)

**Goal**: preview ao vivo em todos os passos, com o mesmo layout da página pública.

**Independent Test**: digitar o título e adicionar uma tarefa; o preview reflete as duas mudanças sem salvar e sem chamadas de rede (quickstart §2).

- [X] T045 [US4] [FE] Extrair o corpo de `frontend/src/Pages/PublicCampaignPage/index.tsx` para `frontend/src/Components/CampaignPageView/index.tsx`, um componente puro por props: `campaign`, `prizes`, `entryMethods`, `entryStates`, `participant`, `leaderboard`, `mode: 'live' | 'preview'` e callbacks opcionais. A `PublicCampaignPage` passa a só buscar dados e renderizar o `CampaignPageView` em modo `live`, sem mudança de comportamento.
- [X] T046 [P] [US4] [FE] Criar `frontend/src/Services/campaignPreviewModel.ts`, com `buildPreviewModel(formState)` que devolve as props do `CampaignPageView` (tarefas na ordem, estados `available` ou `locked` quando o desbloqueio > 0, prêmios, tema). Criar `frontend/src/test/campaignPreview.test.tsx` (mapeamento; o preview não chama `publicService`).
- [X] T047 [US4] [FE] Criar `frontend/src/Components/CampaignPreview/index.tsx`:
  - moldura de celular de 375 px;
  - região com `aria-label` "Preview da página da campanha" e conteúdo `inert`;
  - em ≥ 1280 px fica sticky à direita;
  - abaixo disso, o botão "Ver preview" abre um `Modal` em tela cheia, fecha com `Esc` e devolve o foco ao botão.
- [X] T048 [US4] [FE] Integrar o `CampaignPreview` em `frontend/src/Pages/CampaignBuilderPage/index.tsx`: layout de 3 colunas em `xl` (passos | formulário | preview) e o botão abaixo de `xl`, alimentado por `buildPreviewModel` a cada render. Adicionar as chaves `campaignBuilder.preview.*` nos 3 idiomas.

**Checkpoint**: preview em todos os passos, a 1280 px e a 375 px.

---

## Phase 7: User Story 5 - Página pública mobile-first e atalho do olho (P3)

**Goal**: página pública em coluna única para celular; o olho abre a página pública.

**Independent Test**: `/c/demo` a 375 px sem rolagem horizontal; o olho da lista abre `/c/demo` em nova aba (quickstart §4).

- [X] T049 [US5] [FE] Em `frontend/src/Components/CampaignPageView/index.tsx`:
  - trocar o grid `lg:grid-cols-3` por uma coluna `max-w-xl mx-auto`, na ordem hero → status e contador → inscrição ou progresso → tarefas → prêmios → ranking → termos;
  - alvos ≥ 44 px e sem largura fixa que cause rolagem a partir de 320 px.

  Conferir que `frontend/src/Pages/WidgetPage/index.tsx` não regrediu.
- [X] T050 [US5] [FE] Em `frontend/src/Pages/CampaignSearchPage/index.tsx`, fazer o olho virar `<a href={basename + '/c/' + slug} target="_blank" rel="noopener noreferrer">` com `aria-label` `campaignSearch.actions.openPublicNamed`, e adicionar a chave nos 3 idiomas. Atualizar `frontend/src/test/routes.test.tsx` se ele cobrir o link.

**Checkpoint**: todas as stories entregues.

---

## Phase 8: Polish & Cross-Cutting

- [X] T051 [MAIN] Rodar `dotnet build`, `dotnet test`, `npm run build` e `npm test` e comparar com o baseline (T001). Registrar em `specs/005-campaign-entry-methods/baseline.md`.
- [X] T052 [MAIN] Executar o quickstart §2–§4 com Docker no WSL2 (`JWT_SECRET` efêmero e `DB_MIGRATE_ON_STARTUP=true`) mais o seed. Testar `complete-entry` via curl para cada `code`. Registrar em `baseline.md`.
- [X] T053 [MAIN] Rodar a auditoria axe (harness da 004 em `scratchpad/axe/`) em `/c/demo` (inscrito e não inscrito), no construtor (passo Métodos de pontuar, modal do catálogo e preview aberto) e na lista de campanhas, a 375 e a 1280 px. Delegar ao `[FE]` as correções até 0 violações A/AA e registrar em `specs/005-campaign-entry-methods/a11y.md`.
- [X] T054 [P] [DOC] Criar `docs/METODOS_DE_PONTUAR.pt-BR.md` (conceito, regras de obrigatória, diária e desbloqueio, catálogo e status) e atualizar `README.md` (fluxo de criação em 7 passos).
- [X] T055 [MAIN] Atualizar `CLAUDE.md`:
  - cadeia de providers com `CampaignEntryProvider`;
  - entry methods / `EntryActionType`;
  - `EntryCompletionService`;
  - FluentValidation.

  Marcar todas as tarefas concluídas neste arquivo.

---

## Dependencies & Execution Order

- **Setup (T001–T003)**: sem dependências. T002 (design) deve terminar antes das telas (T023, T024, T036, T047, T049).
- **Foundational (T004–T015)**: bloqueia todas as stories. Ordem do backend: T004 → T005 → T006 → T007 → T008/T009/T010/T011 → T012. Frontend (T013–T015) em paralelo com o backend.
- **US1 (T016–T028)**: depende da Phase 2. Backend T016 → T017 → T018 → testes T019/T020. Frontend T021 → T022 → T023/T024 → T025 → T026 → T027/T028.
- **US2 (T029–T038)**: depende da Phase 2. O backend independe da US1. Para testar ponta a ponta, usa as tarefas do seed (T011), então não depende da UI da US1.
- **US3 (T039–T044)**: depende de T024/T025 (passo `entries` já no construtor).
- **US4 (T045–T048)**: depende de T036 (`EntryMethodCard` com `mode`) e de T039 (passos separados).
- **US5 (T049–T050)**: T049 depende de T045 (o `CampaignPageView` existe). T050 é independente e pode ser adiantada.
- **Polish (T051–T055)**: depois das stories desejadas.

### Arquivos compartilhados (rodar em sequência)

- `CampaignBuilderPage/index.tsx`: T025 → T026 → T039 → T041 → T048.
- `translation.json`: T015 → T027 → T038 → T043 → T048 → T050.
- `PublicCampaignPage/index.tsx`: T037 → T045.

## Parallel Examples

- **Phase 2**: `[BE] T004–T011` em paralelo com `[FE] T013 + T014`.
- **US1**: `[QA] T019 + T020` em paralelo com `[FE] T023 + T024`.
- **US2**: `[BE] T029–T031` em paralelo com `[FE] T034 + T035`; depois `[QA] T032 + T033` em paralelo com `[FE] T036`.
- **US4/US5**: `T046` em paralelo com `T047`; `T050` em qualquer momento depois da Phase 2.

## Implementation Strategy

1. **MVP = Phase 1 + 2 + US1 + US2**: o organizador configura VisitPage e o participante ganha pontos com as regras garantidas. Validar com o quickstart §2 (parte de tarefas) e §3.
2. **Incremento 2 = US3 + US4**: construtor em 7 passos e preview.
3. **Incremento 3 = US5 + Polish**: página pública em coluna, olho, axe e docs.
4. Commit só quando o usuário pedir, com prefixo `fix:`.
