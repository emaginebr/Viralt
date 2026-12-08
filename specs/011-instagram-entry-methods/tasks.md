# Tasks: Métodos de pontuar do Instagram

**Input**: `specs/011-instagram-entry-methods/` (plan.md, spec.md, research.md R1–R12, data-model.md,
contracts/api.md, contracts/frontend-ui.md, quickstart.md)

**Tests**: incluídos, como nas features anteriores. Os testes xUnit ficam com o `qa-developer`, e os
de Vitest com o `react-developer`.

**Agentes**:

| Agente | Área |
|---|---|
| `ux-designer` | `docs/design/` |
| `dotnet-developer` | `backend/` |
| `qa-developer` | testes do backend |
| `react-developer` | `frontend/` |
| `analyst` | `docs/` e README |
| sessão principal | `specs/` e `CLAUDE.md` |

## Format: `[ID] [P?] [Story] Description`

- **[P]**: pode rodar em paralelo (arquivos diferentes, sem dependência pendente)
- **[Story]**: US1 (ações com regras coerentes), US2 (comprovante), US3 (@ do participante)

---

## Phase 1: Setup

- [X] T001 Confirmar a base na branch `011-instagram-entry-methods`:
  - `dotnet test backend/Viralt.Tests`, `npm test` e `npm run build` em `frontend/` passando;
  - anotar os totais em `specs/011-instagram-entry-methods/validation.md`.

---

## Phase 2: Foundational (bloqueia todas as histórias)

### Design (`ux-designer`, em paralelo com o backend)

- [X] T002 [P] D1, formulário do construtor para as 7 ações (`contracts/frontend-ui.md` §1):
  - campos por ação e seletor de modo com explicações (FR-011);
  - linha fixa nas ações sem seletor;
  - validação do perfil e da publicação;
  - alvo e contagens na lista de tarefas;
  - entregar em `docs/design/entry-methods.md` (nova seção "Instagram") e
    `docs/design/mockups/instagram-entry-builder.html`.
- [X] T003 [P] D2, cartões públicos e moderação (`contracts/frontend-ui.md` §2 e §3):
  - Confiança: "Abrir no Instagram" e "Já fiz";
  - Comprovante: @, link ou print, "Enviar comprovante";
  - estados pendente, recusado com motivo, aprovado e "volte amanhã", nos tons claro e escuro;
  - item de Instagram na moderação: @, comprovante, "O que foi pedido";
  - entregar em `docs/design/components.md` e `docs/design/mockups/instagram-entry-cards.html`.

### Base do backend (`dotnet-developer`)

- [X] T004 Tipos (R1, R2), em `backend/Viralt.DTO/Campaign/EntryActionType.cs`:
  - valores 52–57 no enum;
  - comentário do tipo 2 ("Seguir perfil");
  - conjunto `InstagramTypes` e helpers `IsInstagram`;
  - tipo 2 retirado de `LinkTypes` (35 tipos);
  - 2, 53, 54 e 55 em `OnceOnlyTypes`;
  - `Enabled` com 55 tipos.

  Em `backend/Viralt.DTO/Campaign/EntryCompletionResult.cs`, os códigos novos: `PROOF_REQUIRED`,
  `INVALID_PROOF_URL`, `INVALID_INSTAGRAM_HANDLE`, `INSTAGRAM_HANDLE_TAKEN`,
  `INSTAGRAM_HANDLE_LOCKED`.
- [X] T005 [P] Helper `InstagramUrl` (R4) em `backend/Viralt.Domain/Utils/InstagramUrl.cs`:
  - `TryNormalizeProfile`, `TryNormalizePost`, `TryNormalizeHandle`, `IsInstagramUrl`;
  - regra do usuário: 1–30 caracteres `[a-z0-9._]`, sem ponto no início, no fim ou repetido;
  - caminhos reservados recusados;
  - querystring descartada.
- [X] T006 Dados (data-model §2–§3):
  - `MinMentions` em `backend/Viralt.Domain/Models/CampaignEntry.cs`;
  - `InstagramHandle` em `backend/Viralt.Domain/Models/Client.cs`;
  - mapeamento `min_mentions` / `instagram_handle` e o índice único parcial
    `ux_clients_campaign_instagram_handle` em `backend/Viralt.Infra/Context/ViraltContext.cs`;
  - migration `InstagramEntryMethods` com `UPDATE campaign_entries SET daily = false WHERE entry_type = 2`
    em `backend/Viralt.Infra/Migrations/`;
  - `MinMentions` nos DTOs `CampaignEntryInfo` e `CampaignEntryDefinitionInfo` e no mapeamento de
    `backend/Viralt.Domain/Services/CampaignEntryService.cs`.

### Base do frontend (`react-developer`)

- [X] T007 [P] Catálogo e tipos:
  - em `frontend/src/Services/entryActionCatalog.ts` e `frontend/src/types/`:
    - constantes 52–57;
    - categoria `instagram`, a primeira;
    - `kind: 'instagram'`, com tipo 2 fora de `LINK_TYPES`;
    - `onceOnly` por tipo (2, 53, 54, 55);
    - `ENABLED_TYPES` com 55 tipos;
    - `minMentions` e `requireVerification` em `frontend/src/types/campaign.ts`;
  - espelho do helper (R4) em `frontend/src/Services/instagram.ts`;
  - i18n base dos 7 tipos (`name`, `defaultLabel`, `cta`) em
    `frontend/public/locales/{pt,en,es}/translation.json`.

### Gate

- [X] T008 Gate de design (sessão principal):
  - revisar T002–T003: AA, `fieldset`/`legend` no modo, links externos anunciados, estado que não
    depende só da cor, alvos ≥ 44 px, axe 0 nos mockups a 375 e 1280 px;
  - registrar em `specs/011-instagram-entry-methods/validation.md`.

**Checkpoint**: tipos, dados, helper, catálogo e design aprovados.

---

## Phase 3: User Story 1 - Ações de Instagram com regras coerentes (Priority: P1) 🎯 MVP

**Goal**: o organizador configura as 7 ações com os campos certos e sem opções sem sentido. As seis
que aceitam Confiança são concluídas como links.

**Independent Test**: quickstart §1, §2 e §4. Daily recusado em 2/53/54/55, perfil e publicação
normalizados, conclusão em Confiança, tarefa tipo 2 antiga migrada sem perder pontos.

- [X] T009 [US1] Validador (data-model §2) em `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs`:
  - perfil obrigatório em 2 e 52, opcional em 57;
  - publicação obrigatória em 53–56;
  - `entry_label` até 100 (palavra em 54, hashtags `#[\p{L}\p{N}_]{1,100}` em 57);
  - 57 com hashtag ou perfil;
  - `min_mentions` 1–5 só em 55;
  - `require_verification` falso em 52 e verdadeiro em 57;
  - daily proibido em 2/53/54/55;
  - mensagens de `contracts/api.md` §1.
- [X] T010 [US1] Normalização na gravação em `backend/Viralt.Domain/Services/CampaignEntryService.cs`:
  - `target_url` com `InstagramUrl` (perfil ou publicação conforme o tipo);
  - hashtags com espaço único e trim;
  - `min_mentions` nulo fora do 55.
- [X] T011 [US1] Conclusão em Confiança em `backend/Viralt.Domain/Services/EntryCompletionService.cs`:
  - tipos de Instagram com `RequireVerification == false` concluem como link, ignorando o `entryValue`;
  - com `true` (e sempre no 57), recusa `PROOF_REQUIRED`;
  - `IsCompletable` atualizado.
- [X] T012 [US1] Contagens (R9):
  - `stats { approved, pending, rejected }` por tarefa, numa consulta agrupada em `client_entries`,
    no `GET api/CampaignEntry/list/{campaignId}`;
  - arquivos: `backend/Viralt.API/Controllers/CampaignEntryController.cs`,
    `backend/Viralt.Domain/Services/CampaignEntryService.cs` e DTO `EntryStatsInfo` em
    `backend/Viralt.DTO/Campaign/`.
- [X] T013 [US1] GraphQL em `backend/Viralt.GraphQL/Types/CampaignEntryType.cs`:
  - `minMentions` e `requireVerification` expostos;
  - `entryValue` continua oculto.
- [X] T014 [P] [US1] Testes xUnit (`qa-developer`) em `backend/Viralt.Tests/Domain/Utils/InstagramUrlTests.cs`,
  `backend/Viralt.Tests/Domain/Validators/CampaignEntryValidatorInstagramTests.cs` e
  `backend/Viralt.Tests/Domain/Services/EntryCompletionInstagramTests.cs`, cobrindo:
  - normalização (`@Marca`, `marca`, link com `?hl=`, `/reel/`, `/usuario/p/id`, reservados, outro host);
  - cada regra do validador por tipo;
  - Confiança concluindo e `already_completed`;
  - diária no 52/56 em dias diferentes;
  - `PROOF_REQUIRED` no `complete-entry` com Comprovante;
  - `stats`;
  - migração (tipo 2 diário → não diário, com as conclusões preservadas).
- [X] T015 [US1] Construtor:
  - campos por ação (`profile`, `post`, `keyword`, `minMentions`, `hashtags`) e seletor de modo com
    explicações em `frontend/src/Pages/CampaignBuilderPage/steps/EntryKindFields.tsx`;
  - "Diária" oculta nas ações "uma vez" em `frontend/src/Pages/CampaignBuilderPage/steps/EntriesStep.tsx`;
  - alvo (`@marca` / "Publicação") e contagens na lista via `frontend/src/Pages/CampaignBuilderPage/steps/entrySummary.ts`;
  - validação em `frontend/src/Services/instagram.ts`.
- [X] T016 [US1] Cartão público em Confiança:
  - em `frontend/src/Components/EntryMethodCard/index.tsx`: texto por ação ("Seguir @marca",
    "Comentar marcando 2 amigos", "Use a palavra: …", "Publicar com #marca"), "Abrir no Instagram"
    (`target=_blank`, `rel=noopener noreferrer`) e "Já fiz" (`complete-entry`);
  - estado em `frontend/src/Services/entryMethodState.ts`.
- [X] T017 [P] [US1] Testes Vitest em `frontend/src/test/`:
  - catálogo (7 ações na categoria Instagram, `onceOnly`);
  - helper de Instagram;
  - formulário (campos e "Diária" por ação, modo fixo no 52/57);
  - cartão em Confiança.

**Checkpoint**: US1 funciona sozinha (MVP). O problema relatado ("seguir todo dia") está resolvido.

---

## Phase 4: User Story 2 - Verificação por comprovante (Priority: P2)

**Goal**: nas ações em Comprovante, o participante envia o @ e um link ou um print. Os pontos só
entram quando o organizador aprova na moderação.

**Independent Test**: quickstart §3: `PROOF_REQUIRED`, `INVALID_PROOF_URL`, pendente,
`SUBMISSION_PENDING`, recusa com reenvio, aprovação com pontos, print privado no S3 real.

- [X] T018 [US2] `submit-entry` (R6):
  - em `backend/Viralt.API/Controllers/PublicController.cs`: campos `instagramHandle` e `proofUrl` no
    `SubmitEntryRequest`;
  - em `backend/Viralt.Domain/Services/EntrySubmissionService.cs`, aceitar tarefas de Instagram com
    `RequireVerification`:
    - arquivo ou link obrigatório (`PROOF_REQUIRED`);
    - link validado por `IsInstagramUrl` (`INVALID_PROOF_URL`);
    - arquivo com as regras da feature 009;
    - linha pendente com `entry_value = proofUrl`;
    - pendente bloqueia;
    - "uma vez" aprovada bloqueia;
    - diária aprovada hoje bloqueia;
    - recusada libera;
  - tarefas em Confiança → `entry_type_unavailable`.
- [X] T019 [US2] Moderação (R8) em `backend/Viralt.Domain/Services/EntrySubmissionService.cs`:
  - `ListAsync` inclui as linhas de Instagram com `file_key` **ou** `entry_value`;
  - `EntrySubmissionInfo` ganha `ProofUrl`, `InstagramHandle`, `HasFile` e `Requirement`
    (`TargetUrl`, `Keyword`, `Hashtags`, `MinMentions`), em `backend/Viralt.DTO/`;
  - `submission-file/{id}` responde 404 quando não há arquivo.
- [X] T020 [P] [US2] Testes xUnit (`qa-developer`) em `backend/Viralt.Tests/Domain/Services/EntrySubmissionInstagramTests.cs`
  e `backend/Viralt.Tests/API/Controllers/PublicControllerInstagramTests.cs`, cobrindo:
  - todos os códigos de `contracts/api.md` §4;
  - só link, só arquivo, os dois;
  - aprovação com pontos e recusa com reenvio;
  - diária com aprovação hoje;
  - lista de moderação com os campos novos e sem arquivo → 404 no proxy;
  - obrigatória pendente libera as outras.
- [X] T021 [US2] Formulário de comprovante em `frontend/src/Components/EntryMethodCard/InstagramProofForm.tsx`
  (reaproveitar o seletor de arquivo do `UploadForm`):
  - campos @, link e print;
  - estados pendente, recusado com motivo e "volte amanhã";
  - erros por `code` em `role="alert"` com foco no campo;
  - `submitEntry` com `instagramHandle` e `proofUrl` em `frontend/src/Services/publicService.ts`;
  - integração em `index.tsx`.
- [X] T022 [US2] Moderação no painel (componente da lista de envios da feature 009 e o
  `frontend/src/Services/clientService.ts`):
  - itens de Instagram com ícone, `@usuario`, "Abrir comprovante" (nova aba), miniatura do print pelo
    proxy e bloco "O que foi pedido".
- [X] T023 [P] [US2] Testes Vitest em `frontend/src/test/`:
  - formulário de comprovante (validação, envio, estados, códigos);
  - item de Instagram na moderação.

**Checkpoint**: US1 e US2 funcionam. A conferência é feita pelo organizador.

---

## Phase 5: User Story 3 - O @ do participante (Priority: P3)

**Goal**: @ informado uma vez, reaproveitado, único por campanha e travado depois do primeiro aprovado.

**Independent Test**: quickstart §3.3 e §3.5. `INSTAGRAM_HANDLE_TAKEN` para outro participante,
`INSTAGRAM_HANDLE_LOCKED` depois de aprovado, @ preenchido em outra tarefa.

- [X] T024 [US3] Regras do @ (R5) em `backend/Viralt.Domain/Services/EntrySubmissionService.cs`:
  - normalização (`INVALID_INSTAGRAM_HANDLE`);
  - gravação em `clients.instagram_handle`;
  - troca permitida só sem comprovante aprovado (`INSTAGRAM_HANDLE_LOCKED`);
  - @ de outro participante, incluindo a violação do índice único em corrida →
    `INSTAGRAM_HANDLE_TAKEN`.
- [X] T025 [US3] GraphQL:
  - `instagramHandle` no `myParticipant` em `backend/Viralt.GraphQL/Public/Types/MyParticipantInfo.cs`
    e em `backend/Viralt.GraphQL/Public/PublicQuery.cs`;
  - `Ignore(c => c.InstagramHandle)` em `backend/Viralt.GraphQL/Public/Types/ClientPublicType.cs`.
- [X] T026 [P] [US3] Testes xUnit (`qa-developer`) em `backend/Viralt.Tests/Domain/Services/InstagramHandleTests.cs`,
  cobrindo:
  - `@Ana` e `ana` iguais;
  - outro participante recusado na mesma campanha e aceito em outra;
  - troca antes e depois de aprovado;
  - formato inválido;
  - corrida pelo índice único;
  - `myParticipant` com o @ e lista pública sem o @.
- [X] T027 [US3] Pré-preenchimento do @ no `InstagramProofForm` a partir do `myParticipant`, em
  `frontend/src/Contexts/PublicCampaignContext.tsx`, e mensagens de `INSTAGRAM_HANDLE_TAKEN` e
  `INSTAGRAM_HANDLE_LOCKED`, com teste em `frontend/src/test/`.

**Checkpoint**: as três histórias estão completas.

---

## Phase 6: Polish & Cross-Cutting

- [X] T028 i18n completo pt/en/es em `frontend/public/locales/{pt,en,es}/translation.json`:
  - campos, explicações dos modos e textos dos cartões;
  - todos os códigos novos;
  - teste de chaves iguais nos 3 idiomas em `frontend/src/test/`.
- [X] T029 Docker local com S3 real (sessão principal):
  - `docker compose up -d --build`;
  - roteiro de API com os passos do quickstart §1–§4 em `scratchpad/s3/flow11.cjs`;
  - registrar em `specs/011-instagram-entry-methods/validation.md`.
- [X] T030 Axe e interface (sessão principal):
  - construtor, cartões (Confiança, Comprovante, pendente, recusado) e moderação, a 375 e 1280 px,
    claro e escuro, em `scratchpad/axe/ui11.cjs`;
  - resultados em `specs/011-instagram-entry-methods/validation.md`.
- [X] T031 [P] Documentação (`analyst`):
  - `docs/METODOS_DE_PONTUAR.pt-BR.md`: as 7 ações, frequências, modos, comprovante e @; total de
    55 ações;
  - `README.md`.
- [X] T032 `CLAUDE.md` (sessão principal): tipos de Instagram, `InstagramTypes`, modo em
  `require_verification`, `min_mentions`, `clients.instagram_handle` e total de 55 habilitados.
- [X] T033 Rodada final em sequência:
  - `dotnet test backend/Viralt.Tests`, `npm test` e `npm run build`;
  - totais em `specs/011-instagram-entry-methods/validation.md`.

---

## Dependencies & Execution Order

- **Setup (T001)** → **Foundational (T002–T008)**:
  - T002/T003 (design) e T004–T006 (backend) em paralelo;
  - T007 depois de T004, que é o espelho dos valores;
  - T008 depois de T002/T003.
- **US1 (T009–T017)** depende da fase 2.
  - Backend: T009 → T010 → T011 → T012/T013; T014 depois deles.
  - Frontend: T015/T016 depois de T008 e T013; T017 depois.
- **US2 (T018–T023)** depende de US1 (T011 define o `PROOF_REQUIRED` e o modo).
  - T018 → T019 → T020; T021/T022 depois de T019; T023 depois.
- **US3 (T024–T027)** depende de T018 (mesmo serviço).
  - T024 → T025 → T026; T027 depois de T025.
- **Polish**: T028 pode acompanhar o frontend. T029/T030 depois de todas as histórias. T031 e T032
  em paralelo. T033 no fim.

## Parallel Examples

- Fase 2: T002 e T003 (`ux-designer`) com T004 → T005/T006 (`dotnet-developer`).
- US1: T014 (`qa-developer`) com T015/T016 (`react-developer`).
- US2: T020 (`qa-developer`) com T021/T022 (`react-developer`).
- Polish: T031 (`analyst`) com T029/T030 (sessão principal).

## Implementation Strategy

1. **MVP = US1**: corrige o "seguir todo dia", entrega as 7 ações em Confiança e migra as tarefas
   antigas. Já pode ser validado e publicado.
2. **US2**: acrescenta a conferência por comprovante na moderação existente.
3. **US3**: fecha o @ único e reaproveitado, contra várias inscrições com a mesma conta.
4. A verificação automática fica fora do escopo (Q1: B) e entra numa feature futura.
