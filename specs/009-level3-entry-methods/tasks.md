# Tasks: Métodos de pontuar do nível 3 (fluxo próprio)

**Input**: documentos de design em `specs/009-level3-entry-methods/`
**Prerequisites**: plan.md, spec.md, research.md (R1–R12), data-model.md, contracts/api.md,
contracts/frontend-ui.md, quickstart.md

**Tests**: incluídos. A constitution (Princípio V, checklist do backend) e o plano exigem testes
xUnit (`qa-developer`) e Vitest (`react-developer`).

**Agentes** (constitution, Princípio IV):

- `ux-designer` → `docs/design/`;
- `dotnet-developer` → `backend/` (código de produção);
- `qa-developer` → `backend/Viralt.Tests/`;
- `react-developer` → `frontend/`;
- `analyst` → `docs/` (exceto design) e README;
- sessão principal → gate de design, Docker, quickstart, axe e `specs/`.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: pode rodar em paralelo (arquivos diferentes, sem dependência pendente).
- **[Story]**: US1 (indicar amigos), US2 (envio e compra com moderação), US3 (pesquisa),
  US4 (newsletter), US5 (fidelidade), US6 (configuração no construtor).
- A US6 (construtor) é transversal: a liberação no catálogo fica na fase Foundational e os campos de
  cada ação ficam na história da ação. A fase da US6 fecha o que é comum (seletor e resumos).

---

## Phase 1: Setup

- [X] T001 Confirmar a base: `dotnet test backend/Viralt.Tests`, `npm test` e `npm run build` em `frontend/` passando na branch `009-level3-entry-methods`; anotar os totais em `specs/009-level3-entry-methods/validation.md`
- [X] T002 [P] Confirmar no MinIO local (Docker, serviço `s3`) se um objeto gravado com ACL privada fica inacessível pela URL direta, e registrar o resultado em `specs/009-level3-entry-methods/validation.md` (base da decisão R3)

---

## Phase 2: Foundational (bloqueia todas as histórias)

**⚠️ CRITICAL**: nenhuma história começa antes do gate T010.

### Design (`ux-designer`, em paralelo com o backend)

- [X] T003 [P] D1: cartões públicos das 6 ações (indicação com link/Copiar/Compartilhar/contador/limite/bloqueio; envio com seletor, tipos e limite, número do pedido, estados Em análise, Recusado com motivo e reenvio, Concluída; pesquisa com texto, rádio e checkbox e erros por pergunta; newsletter com caixa de consentimento; fidelidade com Resgatar bônus e recusa), tons claro e escuro, em `docs/design/components.md` e `docs/design/mockups/entry-level3-cards.html`
- [X] T004 [P] D2: campos do construtor do nível 3 e editor de pesquisa (adicionar, reordenar, remover perguntas e opções, tipo, obrigatória) com resumos da tarefa recolhida, em `docs/design/entry-methods.md` (seção nova "Nível 3") e `docs/design/mockups/survey-editor.html`
- [X] T005 [P] D3 + D4: seção "Envios" da tela de participantes (contador de pendentes com texto, filtro, lista, visualizador de imagem/PDF, Aprovar, Recusar com motivo, Exportar newsletter) e textos pt dos estados e erros, em `docs/design/components.md` e `docs/design/mockups/participant-submissions.html`

### Base do backend (`dotnet-developer`)

- [X] T006 Tipos e dados:
  - `Enabled` = 41 + {3, 4, 5, 16, 46, 47} (47), `AnswerTypes` + 46, novos `ModeratedTypes` {5, 16} e `OnceOnlyTypes` {3, 4, 47}, com helpers `IsModerated`/`IsOnceOnly`, em `backend/Viralt.DTO/Campaign/EntryActionType.cs`;
  - `ReferralLimit`, `MinPreviousCampaigns`, `SurveyData` em `backend/Viralt.Domain/Models/CampaignEntry.cs`; `FileKey`, `FileContentType`, `RejectionReason`, `ReviewedAt`, `AnswerData` em `backend/Viralt.Domain/Models/ClientEntry.cs`; `EntryId` em `backend/Viralt.Domain/Models/Referral.cs`;
  - constantes de status de `client_entries` (1 aprovado, 2 em análise, 3 recusado) em `backend/Viralt.DTO/Campaign/EntryCompletionResult.cs` (ou classe `ClientEntryStatus` no mesmo projeto);
  - mapeamentos (`snake_case`, `jsonb`, `varchar` com limites do data-model, FK `fk_campaign_entry_referral` com `ClientSetNull`) em `backend/Viralt.Infra/Context/ViraltContext.cs` e migration `AddLevel3EntryMethods` em `backend/Viralt.Infra/Migrations/`.
- [X] T007 DTOs e mapeamento:
  - `referralLimit`, `minPreviousCampaigns`, `survey` (`EntrySurveyInfo`/`EntrySurveyQuestionInfo`/`EntrySurveyOptionInfo`, novos em `backend/Viralt.DTO/Campaign/EntrySurveyInfo.cs`) em `backend/Viralt.DTO/Campaign/CampaignEntryDefinitionInfo.cs`, com `MapToDto`/`MapToModel` (serialização de `survey_data`) em `backend/Viralt.Domain/Services/CampaignEntryService.cs`;
  - os 9 códigos novos (R11) e `SUBMISSION_ALREADY_REVIEWED`, `SUBMISSION_ENTRY_DELETED`, `DUPLICATE_REFERRAL_ENTRY` em `EntryCompletionCodes` (`backend/Viralt.DTO/Campaign/EntryCompletionResult.cs`);
  - GraphQL: `referralLimit`, `minPreviousCampaigns`, `surveyData` em `backend/Viralt.GraphQL/Types/CampaignEntryType.cs` (privados seguem ignorados) e `rejectionReason` em `myEntries`, sem `fileKey`, `fileContentType` e `answerData` (`backend/Viralt.GraphQL/Public/PublicQuery.cs` e tipo do `ClientEntry`).
- [X] T008 Regras de cumprimento sensíveis à moderação (R2) em `backend/Viralt.Domain/Services/EntryCompletionService.cs`: aprovado conta como cumprido; em análise bloqueia reenvio (`SUBMISSION_PENDING`) e conta para "obrigatória primeiro"; recusado é ignorado; diária considera só aprovados/em análise do dia. Linhas antigas (status 1) não mudam de comportamento

### Base do frontend (`react-developer`)

- [X] T009 [P] Catálogo e tipos: kinds `referral`, `newsletter`, `upload`, `purchase`, `survey`, `loyalty` em `frontend/src/types/entryAction.ts`; `ANSWER_KINDS`, `ANSWER_TYPES` (+46), `KIND_FIELDS` e flag "sem diária" em `frontend/src/Services/entryActionCatalog.ts`; campos novos em `frontend/src/types/campaignEntry.ts` e `frontend/src/types/client.ts` (`status`, `rejectionReason` em `myEntries`); i18n base (`entryActions.<key>.cta` e os 12 códigos em `entryMethod.errors.<code>`) em `frontend/public/locales/{pt,en,es}/translation.json`

### Gate

- [X] T010 Gate de design (sessão principal): revisar T003–T005 (contraste AA nos dois tons, foco visível, `fieldset`/`legend`, `aria-live`, `aria-describedby`, alvos ≥ 44 px, estado não só por cor, sem cor fora dos tokens, axe 0 nos mockups) e registrar em `specs/009-level3-entry-methods/validation.md`

**Checkpoint**: design aprovado, `dotnet build` ok, migration aplicada no Docker e `npm run build` ok.

---

## Phase 3: User Story 1 - Indicar amigos (Priority: P1) 🎯 MVP

**Goal**: indicação confirmada dá os pontos da tarefa, respeitando limite e bloqueio.

**Independent Test**: tarefa de 3 pontos com limite 2; A inscrito; B, C e D pelo link de A → A tem 6
pontos e o cartão mostra "2 de 2".

- [X] T011 [US1] Validador e serviço: `referralLimit` 1–1000 e `daily` falso para os tipos de `OnceOnlyTypes` em `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs`; uma única tarefa tipo 3 por campanha (`DUPLICATE_REFERRAL_ENTRY`) em `backend/Viralt.Domain/Services/CampaignEntryService.cs`
- [X] T012 [US1] `CreditReferral(referrerClientId, campaignId, referralId)` em `backend/Viralt.Domain/Services/EntryCompletionService.cs` (+ interface): tarefa tipo 3 habilitada, regras 4, 6 e 7 para quem indicou, limite por contagem de linhas tipo 3 do participante, grava `client_entries` (status 1) e soma o total no mesmo `SaveChanges`, atualiza `referrals.entry_id`/`bonus_entries_awarded`; `complete-entry` no tipo 3 → `REFERRAL_AUTOMATIC`
- [X] T013 [US1] Inscrição em `backend/Viralt.API/Controllers/PublicController.cs`: remover o ponto fixo (`bonusEntries = 1`), registrar sempre a `Referral` (bônus 0) e chamar `CreditReferral`; ajustar `backend/Viralt.Domain/Services/ReferralService.cs` para não somar pontos por conta própria
- [X] T014 [P] [US1] Testes xUnit (`qa-developer`) em `backend/Viralt.Tests/Domain/Services/EntryCompletionServiceTests.cs`, `backend/Viralt.Tests/Domain/Validators/CampaignEntryValidatorTests.cs` e `backend/Viralt.Tests/Domain/Services/CampaignEntryServiceTests.cs`: crédito com pontos da tarefa; limite; sem tarefa → 0 pontos e `Referral` registrada; tarefa bloqueada (obrigatória/desbloqueio) → sem crédito; campanha fechada; autoindicação; segunda tarefa tipo 3 → erro; diária → erro; `complete-entry` tipo 3 → `REFERRAL_AUTOMATIC`
- [X] T015 [US1] Construtor: campo "Limite de indicações" e resumo em `frontend/src/Pages/CampaignBuilderPage/steps/EntryKindFields.tsx`; validação em `frontend/src/Services/entryMethodValidation.ts`; Diária desabilitada para os kinds sem diária em `frontend/src/Pages/CampaignBuilderPage/steps/EntriesStep.tsx`; ação "Já adicionada" no seletor quando há tarefa tipo 3 em `frontend/src/Components/EntryActionPicker/`
- [X] T016 [US1] Cartão de indicação em `frontend/src/Components/EntryMethodCard/ReferralCard.tsx` (link do participante, Copiar, Compartilhar, contador a partir de `myEntries`, "Limite atingido", texto de bloqueio, preview inerte) e integração em `frontend/src/Components/EntryMethodCard/index.tsx`
- [X] T017 [P] [US1] Testes Vitest em `frontend/src/test/`: catálogo (tipo 3 habilitado), validação do limite, cartão (contador, limite, bloqueado, visitante não inscrito)

**Checkpoint**: US1 funciona sozinha (quickstart passo 2).

---

## Phase 4: User Story 2 - Envio de arquivo e compra manual com moderação (Priority: P1)

**Goal**: envio privado, estado Em análise, aprovação credita, recusa permite reenvio.

**Independent Test**: enviar JPG, ver "Em análise", aprovar como dono → pontos e "Concluída"; recusar
outro com motivo → participante vê o motivo e reenvia.

- [X] T018 [US2] Armazenamento (skill `dotnet-s3`): `UploadSubmissionAsync` (JPG/PNG/WEBP/GIF/PDF por assinatura, `%PDF-`, até 10 MB, ACL privada, chave `submissions/{campaignId}/{guid}.{ext}`) e `OpenReadAsync` em `backend/Viralt.Infra.Interfaces/AppServices/IImageAppService.cs` e `backend/Viralt.Infra/AppServices/ImageAppService.cs`
- [X] T019 [US2] Validador: tipo 5 `instructions` obrigatório até 500; tipo 16 `instructions` e `entryLabel` opcionais em `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs`
- [X] T020 [US2] `EntrySubmissionService` (novo, + interface) em `backend/Viralt.Domain/Services/EntrySubmissionService.cs`: `SubmitAsync` (regras 1–8 do `EntryCompletionService` reaproveitadas, tipo moderado, arquivo, `orderNumber` ≤ 100, upload, linha status 2 com 0 pontos), `ListAsync(ownerId, campaignId, status)`, `OpenFileAsync(ownerId, clientEntryId)`, `ApproveAsync` (pontos atuais da tarefa, soma no total, `reviewed_at`), `RejectAsync(reason ≤ 300)`; erros `SUBMISSION_ALREADY_REVIEWED`/`SUBMISSION_ENTRY_DELETED`; consultas em `backend/Viralt.Infra/Repository/ClientEntryRepository.cs` (+ interface); `complete-entry` nos tipos 5/16 → `FILE_REQUIRED`
- [X] T021 [US2] Endpoints: `POST api/Public/submit-entry` (multipart, `RequestSizeLimit` 11 MB, policy `entry-upload`) em `backend/Viralt.API/Controllers/PublicController.cs`; `GET submissions/{campaignId}`, `GET submission-file/{clientEntryId}` (`inline`, `nosniff`, `private, no-store`), `POST submissions/{id}/approve` e `/reject` em `backend/Viralt.API/Controllers/ClientController.cs`; policy `entry-upload` (5/min por IP) e DI em `backend/Viralt.Application/Startup.cs`; DTO `EntrySubmissionInfo` em `backend/Viralt.DTO/Campaign/EntrySubmissionInfo.cs`
- [X] T022 [P] [US2] Testes xUnit (`qa-developer`) em `backend/Viralt.Tests/Domain/Services/EntrySubmissionServiceTests.cs`, `backend/Viralt.Tests/Infra/AppServices/ImageAppServiceTests.cs` e `backend/Viralt.Tests/API/Controllers/ClientControllerSubmissionsTests.cs`: assinatura válida/inválida (exe renomeado), PDF, tamanho, ACL privada no `PutObjectRequest`, pendente bloqueia reenvio, recusado permite, aprovação soma pontos atuais, decisão dupla → 409, tarefa removida → 409, outro dono → 404, pendente conta para obrigatória, `complete-entry` → `FILE_REQUIRED`, `myEntries` sem `fileKey`
- [X] T023 [US2] Serviços e estado no frontend: `submitEntry` (`FormData`) em `frontend/src/Services/publicService.ts`; `listSubmissions`, `getSubmissionFile` (Blob), `approveSubmission`, `rejectSubmission` em `frontend/src/Services/clientService.ts`; estados `pending` e `rejected` em `frontend/src/Services/entryMethodState.ts`; métodos no contexto em `frontend/src/Contexts/PublicCampaignContext.tsx` e `frontend/src/Contexts/ClientContext.tsx`
- [X] T024 [US2] Construtor: campos dos tipos 5 e 16 e resumos em `frontend/src/Pages/CampaignBuilderPage/steps/EntryKindFields.tsx` e validação em `frontend/src/Services/entryMethodValidation.ts`
- [X] T025 [US2] Cartão de envio em `frontend/src/Components/EntryMethodCard/UploadForm.tsx` (input de arquivo rotulado, tipos e limite descritos, checagem local, número do pedido, estados Em análise/Recusado/Concluída, erros em `aria-live`, preview inerte)
- [X] T026 [US2] Seção "Envios" em `frontend/src/Pages/ParticipantListPage/SubmissionsPanel.tsx` (contador de pendentes, filtro, lista, visualizador via Blob com `URL.revokeObjectURL`, PDF em nova aba, Aprovar, Recusar com motivo) e integração em `frontend/src/Pages/ParticipantListPage/index.tsx`
- [X] T027 [P] [US2] Testes Vitest em `frontend/src/test/`: estados `pending`/`rejected`, `UploadForm` (tipo e tamanho locais, envio, erros), `SubmissionsPanel` (aprovar, recusar com motivo, filtro)

**Checkpoint**: US2 funciona sozinha (quickstart passos 3 e 4).

---

## Phase 5: User Story 3 - Pesquisa (Priority: P2)

**Goal**: pesquisa com até 10 perguntas, conferida no servidor, respostas no modal.

**Independent Test**: pesquisa com texto obrigatória, única e múltipla; sem a obrigatória →
`INVALID_SURVEY`; completa → pontos e respostas no modal.

- [X] T028 [US3] Validador da pesquisa (1–10 perguntas, ids únicos, `kind`, opções 2–10, limites de texto) em `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs` (validadores filhos para pergunta e opção)
- [X] T029 [US3] `surveyAnswers` no request de `complete-entry` (`backend/Viralt.DTO/Campaign/`), conferência e gravação do retrato em `answer_data` (`INVALID_SURVEY` + `erros` por pergunta) em `backend/Viralt.Domain/Services/EntryCompletionService.cs`; tipo 46 em `GetAnswersAsync` com `answers` em `backend/Viralt.Domain/Services/EntryAnswerService.cs` e `backend/Viralt.DTO/Campaign/EntryAnswerInfo.cs`
- [X] T030 [P] [US3] Testes xUnit (`qa-developer`): validador da pesquisa (limites, ids repetidos, escolha sem opções, texto com opções), cumprimento (obrigatória vazia, opção inexistente, duas opções em `single`, pergunta desconhecida, sucesso com retrato), respostas com tipo 46 e texto antigo após edição, em `backend/Viralt.Tests/Domain/Validators/CampaignEntryValidatorTests.cs`, `backend/Viralt.Tests/Domain/Services/EntryCompletionServiceTests.cs` e `backend/Viralt.Tests/Domain/Services/EntryAnswersTests.cs`
- [X] T031 [US3] Editor de pesquisa em `frontend/src/Pages/CampaignBuilderPage/steps/SurveyEditor.tsx` (ids gerados no cliente, reordenar com botões, remover, tipo, obrigatória, opções) com validação em `frontend/src/Services/entryMethodValidation.ts` e integração em `EntryKindFields.tsx`
- [X] T032 [US3] Formulário da pesquisa em `frontend/src/Components/EntryMethodCard/SurveyForm.tsx` (`fieldset`/`legend`, rádio/checkbox/texto, erros por pergunta com `aria-describedby`, resumo em `aria-live`) e `surveyAnswers` em `frontend/src/Services/publicService.ts`
- [X] T033 [US3] Seção da pesquisa no modal em `frontend/src/Pages/ParticipantListPage/AnswersModal.tsx` (pergunta → resposta, lista na múltipla, texto puro)
- [X] T034 [P] [US3] Testes Vitest: editor (adicionar/remover/reordenar, erros), formulário (obrigatória, envio), modal com pesquisa e `<script>` literal

**Checkpoint**: US3 funciona sozinha (quickstart passo 5).

---

## Phase 6: User Story 4 - Newsletter (Priority: P2)

**Goal**: consentimento explícito gravado e lista exportável.

**Independent Test**: dois aceites → CSV com 2 linhas e o texto aceito.

- [X] T035 [US4] Validador (tipo 4: `entryLabel` obrigatório até 300) e cumprimento (`consent`, `EMAIL_REQUIRED`, `CONSENT_REQUIRED`, texto atual em `entry_value`) em `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs` e `backend/Viralt.Domain/Services/EntryCompletionService.cs`; campo `consent` no request
- [X] T036 [US4] `NewsletterExportService` (novo, + interface) em `backend/Viralt.Domain/Services/NewsletterExportService.cs` (CSV UTF-8 com BOM, escape de aspas, prefixo `'` em `=`/`+`/`-`/`@`) e `GET api/Client/newsletter/{campaignId}` (dono, 404 para outro) em `backend/Viralt.API/Controllers/ClientController.cs`
- [X] T037 [P] [US4] Testes xUnit (`qa-developer`): consentimento falso, sem e-mail, sucesso com texto da época, CSV (BOM, aspas, fórmula, só tipo 4, outro dono → 404) em `backend/Viralt.Tests/Domain/Services/NewsletterExportServiceTests.cs` e `EntryCompletionServiceTests.cs`
- [X] T038 [US4] Construtor (texto de consentimento), cartão `frontend/src/Components/EntryMethodCard/ConsentForm.tsx` (checkbox com o texto como `label`, erro, sem e-mail explicado) e botão "Exportar newsletter (CSV)" em `frontend/src/Pages/ParticipantListPage/index.tsx` com `exportNewsletter` em `frontend/src/Services/clientService.ts`
- [X] T039 [P] [US4] Testes Vitest: consentimento obrigatório, participante sem e-mail, botão de exportação só com tarefa tipo 4

**Checkpoint**: US4 funciona sozinha (quickstart passo 6).

---

## Phase 7: User Story 5 - Bônus de fidelidade (Priority: P3)

**Goal**: pontos para quem participou de N campanhas anteriores do mesmo dono.

**Independent Test**: X inscrito na campanha A e em B → resgata; Y novo → `LOYALTY_NOT_ELIGIBLE`.

- [X] T040 [US5] Validador (tipo 47: `minPreviousCampaigns` 1–10, nulo → 1) e cumprimento (`EMAIL_REQUIRED`, `LOYALTY_NOT_ELIGIBLE` com mensagem fixa) em `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs` e `backend/Viralt.Domain/Services/EntryCompletionService.cs`; consulta `CountOtherCampaignsByEmail(ownerUserId, email, excludeCampaignId)` em `backend/Viralt.Infra/Repository/ClientRepository.cs` (+ interface)
- [X] T041 [P] [US5] Testes xUnit (`qa-developer`): elegível, novo, só em campanha de outro dono, mínimo 2 com 1 campanha, e-mail com caixa diferente, mensagem sem números, em `EntryCompletionServiceTests.cs` e `CampaignEntryValidatorTests.cs`
- [X] T042 [US5] Construtor (mínimo de campanhas, resumo) e botão "Resgatar bônus" com recusa em `aria-live` em `frontend/src/Pages/CampaignBuilderPage/steps/EntryKindFields.tsx` e `frontend/src/Components/EntryMethodCard/index.tsx`, com teste Vitest em `frontend/src/test/`

**Checkpoint**: US5 funciona sozinha (quickstart passo 7).

---

## Phase 8: User Story 6 - Configuração no construtor (Priority: P1)

**Goal**: as 6 ações configuráveis com o mesmo padrão das demais.

**Independent Test**: adicionar as 6 ações, salvar, recarregar e conferir; "Escolher ação" mostra 47
disponíveis e 2 "Em breve".

- [X] T043 [US6] Revisar `frontend/src/Pages/CampaignBuilderPage/steps/EntriesStep.tsx`, `formState.ts` e `frontend/src/Services/campaignPreviewModel.ts` para ida e volta dos campos novos (incluindo `survey`) e preview inerte dos 6 cartões; testes Vitest do catálogo (47 disponíveis, só 14 e 15 "Em breve") e do round-trip em `frontend/src/test/`

---

## Phase 9: Polish & Cross-Cutting

- [X] T044 Textos finais em pt, en e es (construtor, cartões, estados, moderação, exportação, erros) em `frontend/public/locales/{pt,en,es}/translation.json` (`react-developer`)
- [X] T045 Docker + quickstart (sessão principal): subir com a migration, rodar o fluxo de API do nível 3 (script em `scratchpad/s3/flow9.cjs`), regressão com `flow8.cjs`, rate limit `entry-upload`, acesso direto ao objeto no MinIO negado; registrar em `specs/009-level3-entry-methods/validation.md`
- [X] T046 axe e interface (sessão principal, `scratchpad/axe/ui9.cjs`): página pública com os 6 cartões (claro e escuro), editor de pesquisa, seção "Envios" e modal "Respostas", a 375 e 1280 px → 0 violações; registrar em `validation.md`
- [X] T047 [P] Documentação (`analyst`): `docs/METODOS_DE_PONTUAR.pt-BR.md` (mapa com nível 3 disponível, catálogo 47, campos, regras R2, indicação, moderação, privacidade dos arquivos, pesquisa, newsletter e CSV, fidelidade, endpoints, diagramas) e `README.md`
- [X] T048 [P] `CLAUDE.md` (sessão principal): bullet "Entry methods" com 47 tipos, moderação, `submit-entry`/`entry-upload`, endpoints de moderação e newsletter, arquivos privados
- [X] T049 Rodada final: `dotnet test`, `npm test`, `npm run build`; totais em `validation.md`; marcar as tarefas

---

## Dependencies & Execution Order

- **Setup (T001–T002)** → **Foundational (T003–T010)**. T006 → T007 → T008. T009 depende só do contrato. O gate T010 bloqueia o frontend das histórias; o backend das histórias pode começar após T008.
- **Histórias**: US1, US2, US3, US4 e US5 são independentes entre si depois da Foundational (todas tocam `CampaignEntryValidator.cs` e `EntryCompletionService.cs`, então os blocos de backend rodam **em sequência** no mesmo agente: T011–T013 → T019–T021 → T028–T029 → T035–T036 → T040). US6 (T043) depende das cinco.
- Dentro de cada história: backend → testes xUnit (`qa-developer`) ∥ frontend (`react-developer`) → testes Vitest.
- **Polish**: T044–T049 depois das histórias; T047 e T048 em paralelo.

### Parallel Opportunities

- T003, T004, T005 (design) ∥ T006–T008 (backend) ∥ T009 (frontend base).
- Em cada história, os testes xUnit [P] rodam em paralelo com o frontend da mesma história.
- Exemplo US2: depois de T021, `qa-developer` faz T022 enquanto `react-developer` faz T023–T026.

## Implementation Strategy

1. **MVP**: Setup + Foundational + US1 (indicação), que destrava o motor viral com a menor mudança.
2. **Incremento 2**: US2 (moderação), a parte de maior risco (arquivos privados), validada logo.
3. **Incremento 3**: US3 e US4; depois US5 e US6.
4. Cada checkpoint é validado pelo passo correspondente do `quickstart.md` antes de seguir.
