# Tasks: Mapeamento das formas de pontuar e liberação das mais simples

**Input**: documentos de design em `specs/008-simple-entry-methods/`
**Prerequisites**: plan.md, spec.md, research.md (R1–R9), data-model.md, contracts/api.md,
contracts/frontend-ui.md, quickstart.md

**Tests**: incluídos. O plano e os contratos (`contracts/api.md §Testes`,
`contracts/frontend-ui.md §Testes Vitest`) exigem testes xUnit (`qa-developer`) e Vitest
(`react-developer`).

**Agentes** (constitution, Princípio IV):

- `ux-designer` → `docs/design/`;
- `dotnet-developer` → `backend/` (código de produção);
- `qa-developer` → `backend/Viralt.Tests/`;
- `react-developer` → `frontend/`;
- `analyst` → `docs/` (exceto design) e README;
- sessão principal → gate de design, Docker, quickstart, axe e `specs/`.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: pode rodar em paralelo (arquivos diferentes, sem dependência pendente).
- **[Story]**: US1 (ações de link), US2 (ações com resposta), US3 (respostas para o organizador).

---

## Phase 1: Setup

**Purpose**: confirmar o ponto de partida antes de mexer no código.

- [X] T001 Confirmar a base: `dotnet test backend/Viralt.Tests` e `npm test` + `npm run build` em `frontend/` passando na branch `008-simple-entry-methods`; anotar os totais em `specs/008-simple-entry-methods/validation.md`
- [X] T002 [P] Ler `docs/METODOS_DE_PONTUAR.pt-BR.md` §"Como habilitar uma ação nova" e `docs/design/entry-picker-redesign.md` (cores e ícones das plataformas) e registrar divergências com o data-model em `specs/008-simple-entry-methods/validation.md`

---

## Phase 2: Foundational (bloqueia todas as histórias)

**Purpose**: design aprovado e a base do backend (tipos, colunas, DTO, GraphQL) pronta.

**⚠️ CRITICAL**: nenhuma história começa antes do gate T007.

### Design (`ux-designer`, em paralelo com o backend)

- [X] T003 [P] D1: textos do botão (pt, en, es) das 40 ações liberadas, com o ícone e a cor de cada plataforma, em `docs/design/entry-methods.md` (seção nova "Ações de link")
- [X] T004 [P] D2 + D3: cartão público das ações com resposta (código secreto, pergunta, carteira, personalizada e agenda, com estados vazio, enviando, erro `WRONG_CODE`/`TOO_MANY_ATTEMPTS` com tempo/`INVALID_ANSWER`/`INVALID_WALLET` e sucesso) e campos do construtor para os tipos 6, 7, 8, 22 e 49 (código com mostrar/ocultar) em `docs/design/components.md` e `docs/design/mockups/entry-answer-cards.html`
- [X] T005 [P] D4: modal "Respostas" da lista de participantes (agrupado por tarefa, "Sem resposta", texto puro) em `docs/design/components.md` e `docs/design/mockups/participant-answers-modal.html`

### Base do backend (`dotnet-developer`)

- [X] T006 Base de tipos e dados:
  - `EntryActionTypes.LinkTypes` (36 tipos: 1, 2, 9–13, 17–21, 23–45, 48), `AnswerTypes` {7, 8, 22} e `Enabled` = `LinkTypes` ∪ {6, 7, 8, 22, 49} (41) em `backend/Viralt.DTO/Campaign/EntryActionType.cs`;
  - `EventStartAt`/`EventEndAt` em `backend/Viralt.Domain/Models/CampaignEntry.cs` e em `backend/Viralt.DTO/Campaign/CampaignEntryDefinitionInfo.cs` (com o `MapToDto`/`MapToModel` do serviço);
  - mapeamento `event_start_at`/`event_end_at` (`timestamp without time zone`, nulos) em `backend/Viralt.Infra/Context/ViraltContext.cs`;
  - migration `AddEntryEventDates` em `backend/Viralt.Infra/Migrations/`;
  - campos `eventStartAt`/`eventEndAt` no GraphQL público, com `EntryValue`, `ExternalProvider` e `ExternalEntryId` ainda ignorados, em `backend/Viralt.GraphQL/Types/CampaignEntryType.cs`.

### Gate

- [X] T007 Gate de design (sessão principal): revisar T003–T005 (contraste AA nos dois temas, foco visível, `aria-live` nos erros, alvos ≥ 44 px, sem cor fora dos tokens) e registrar a aprovação em `specs/008-simple-entry-methods/validation.md`

**Checkpoint**: design aprovado, `dotnet build` ok e a migration aplicada no Docker.

---

## Phase 3: User Story 1 - Ações de link em redes e plataformas (Priority: P1) 🎯 MVP

**Goal**: as 35 ações de link ficam disponíveis com o mecanismo do Visitar página.

**Independent Test**: criar uma campanha com "Seguir no Instagram" e "Inscrever-se no YouTube",
publicar e, como participante, clicar em cada cartão: o link abre em nova aba e os pontos entram.

### Backend (US1)

- [X] T008 [US1] Trocar `== EntryActionType.VisitPage` por `EntryActionTypes.LinkTypes.Contains(...)` no bloco de `targetUrl` obrigatória (absoluta, `http(s)`, até 500) em `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs`
- [X] T009 [US1] Usar `LinkTypes` no cumprimento por honra (ignorando `entryValue`) e recusar tipos fora de `Enabled` em `backend/Viralt.Domain/Services/EntryCompletionService.cs`
- [X] T010 [US1] Testes xUnit (`qa-developer`):
  - `CampaignEntryValidator`: link sem URL, URL relativa, `ftp:` e URL com mais de 500 caracteres → erro; URL válida → ok; nível 3 (tipo 3) e nível 4 (tipo 14) → recusados.
  - `EntryCompletionService`: um tipo de link (2) credita; as regras de obrigatória, desbloqueio e diária valem para o tipo 2; tipo 3 → recusado.

  Arquivos: `backend/Viralt.Tests/Domain/Validators/CampaignEntryValidatorTests.cs` e `backend/Viralt.Tests/Domain/Services/EntryCompletionServiceTests.cs`.

### Frontend (US1)

- [X] T011 [P] [US1] Adicionar `kind` (`'link' | 'custom' | 'question' | 'secretCode' | 'wallet' | 'calendar'`) e `ctaKey` em `EntryActionDefinition`, em `frontend/src/types/entryAction.ts`
- [X] T012 [US1] Atualizar o catálogo:
  - `ENABLED_TYPES` com os 41 tipos do backend;
  - `kind: 'link'` e `ctaKey` nas 36 ações de link;
  - `EXTRA_FIELDS` com `targetUrl` para link.

  Arquivo: `frontend/src/Services/entryActionCatalog.ts`. Depende de T011.
- [X] T013 [US1] Validar o `targetUrl` obrigatório para todo `kind === 'link'` (hoje só o tipo 1) em `frontend/src/Services/entryMethodValidation.ts`
- [X] T014 [US1] Mostrar o campo de link e o resumo com o link para todo `kind === 'link'` em `frontend/src/Pages/CampaignBuilderPage/steps/EntriesStep.tsx`
- [X] T015 [US1] Ajustes no cartão e no estado:
  - cartão de link com o ícone, a cor e o texto `entryActions.<key>.cta` da plataforma, abrindo em nova aba, em `frontend/src/Components/EntryMethodCard/`;
  - tarefa de link sem URL (seed legado) oculta na página pública, em `frontend/src/Services/entryMethodState.ts`.
- [X] T016 [P] [US1] Adicionar `entryActions.<key>.cta` das 36 ações de link (textos D1) em `frontend/public/locales/{pt,en,es}/translation.json`
- [X] T017 [US1] Testes Vitest:
  - catálogo com 41 disponíveis e os níveis 3/4 indisponíveis;
  - validação de link;
  - cartão de link com o CTA da plataforma e sem URL oculto.

  Arquivos: `frontend/src/test/entryActionCatalog.test.ts` e `frontend/src/test/entryMethodCard.test.tsx`.

**Checkpoint**: US1 funciona sozinha. O Visitar página continua sem regressão (SC-005).

---

## Phase 4: User Story 2 - Ações com resposta do participante (Priority: P1)

**Goal**: código secreto, pergunta bônus, ação personalizada, carteira e agenda funcionam de ponta a
ponta.

**Independent Test**: com uma tarefa "Código secreto" `VIRALT2026`, um código errado é recusado sem
pontos e o certo (`viralt2026 `) credita.

### Backend (US2)

- [X] T018 [US2] Blocos `When` por tipo (data-model §3):
  - 6: `instructions` 1–500 e `targetUrl` opcional válida;
  - 7: `entryLabel` 1–300;
  - 8: `entryValue` 1–100, sem espaço nas pontas, e `instructions` ≤ 500;
  - 22: `entryLabel` ≤ 60;
  - 49: `entryLabel` ≤ 300, `eventEndAt` ≥ `eventStartAt`, e sem `eventEndAt` a campanha precisa ter `endTime`.

  Arquivo: `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs`.
- [X] T019 [US2] Validação por tipo antes de gravar (contracts/api.md):
  - 8: limite antes da comparação → `TOO_MANY_ATTEMPTS` + `retryAfterSeconds`; comparação `Trim` + ignorando caixa em tempo constante → `WRONG_CODE`. O contador por (cliente, tarefa) fica no `IMemoryCache`: 5 erros → 10 min, e o acerto zera.
  - 7: 1–300 → `INVALID_ANSWER`.
  - 22: 26–128, `[A-Za-z0-9:_-]` → `INVALID_WALLET`.
  - Gravar o `entryValue` aparado em `client_entries.entry_value` só nos tipos 7, 8 e 22 (`null` nos demais).

  Arquivo: `backend/Viralt.Domain/Services/EntryCompletionService.cs`.
- [X] T020 [US2] Incluir `retryAfterSeconds` (opcional) na resposta de recusa do `complete-entry` no DTO de resultado em `backend/Viralt.DTO/` e em `backend/Viralt.API/Controllers/PublicController.cs`
- [X] T021 [US2] Rate limit e cache:
  - registrar `AddMemoryCache` e a policy de rate limit `entry` (30/min por IP, 429) em `backend/Viralt.Application/Startup.cs`;
  - aplicar `[EnableRateLimiting("entry")]` no `complete-entry` em `backend/Viralt.API/Controllers/PublicController.cs`.
- [X] T022 [US2] Testes xUnit (`qa-developer`):
  - validador: caso válido e inválido para os tipos 6, 7, 8, 22 e 49, incluindo agenda sem `eventEndAt` e sem `endTime`;
  - cumprimento: código certo, errado e com caixa/espaços diferentes; 5 erros bloqueiam e devolvem `retryAfterSeconds`; o acerto zera o contador; pergunta vazia e com 301 caracteres; carteira inválida e válida; resposta gravada só nos tipos 7, 8 e 22;
  - GraphQL público: `CampaignEntryType` não expõe `entryValue` (o código nunca aparece).

  Arquivos: `backend/Viralt.Tests/Domain/Validators/CampaignEntryValidatorTests.cs`, `backend/Viralt.Tests/Domain/Services/EntryCompletionServiceTests.cs` e `backend/Viralt.Tests/GraphQL/CampaignEntryTypeTests.cs`.

### Frontend (US2)

- [X] T023 [P] [US2] Adicionar `entryLabel`, `entryValue`, `instructions`, `eventStartAt` e `eventEndAt` nos tipos da tarefa e `retryAfterSeconds`/`code` no resultado do `complete-entry`, em `frontend/src/types/campaignEntry.ts`
- [X] T024 [US2] Catálogo e validação:
  - `kind`/`ctaKey` dos tipos 6, 7, 8, 22 e 49 e os `EXTRA_FIELDS` do contrato em `frontend/src/Services/entryActionCatalog.ts`;
  - regras por tipo (data-model §3) em `frontend/src/Services/entryMethodValidation.ts`.
- [X] T025 [US2] Formulário e resumo por `kind` em `frontend/src/Pages/CampaignBuilderPage/steps/EntriesStep.tsx`:
  - campos com rótulo, dica e erro;
  - código como `type="password"` com botão mostrar/ocultar;
  - datas do evento;
  - resumo recolhido com a pergunta, "Código definido" (sem o código), a rede e a data do evento.
- [X] T026 [US2] Incluir `entryLabel`, `entryValue`, `instructions`, `eventStartAt` e `eventEndAt` no envio e na leitura das tarefas do organizador em `frontend/src/Services/campaignEntryService.ts` (ou no serviço que salva as tarefas no construtor) e no modelo do preview em `frontend/src/Services/campaignPreviewModel.ts`
- [X] T027 [US2] Ler `entryLabel`, `instructions`, `eventStartAt` e `eventEndAt` na query pública (nunca `entryValue`) e enviar `entryValue` no `completeEntry` em `frontend/src/Services/publicService.ts`
- [X] T028 [P] [US2] Criar `frontend/src/Services/calendarLinks.ts`:
  - `buildIcs(event)`: RFC 5545 com `VEVENT`, `UID`, `DTSTAMP`, `DTSTART`/`DTEND` em UTC, `SUMMARY` e `DESCRIPTION` com o link da campanha, escapando `,;\` e quebras;
  - `downloadIcs` via Blob;
  - `googleCalendarUrl(event)` com `action=TEMPLATE&text&dates&details`;
  - padrão: título = título da campanha, início/fim = `eventStartAt`/`eventEndAt` ou o fim da campanha.
- [X] T029 [US2] Cartões em `frontend/src/Components/EntryMethodCard/`:
  - `question`, `secretCode` e `wallet`: campo com rótulo, Enviar, erro por `code` em `aria-live` (com os minutos em `TOO_MANY_ATTEMPTS`) e sucesso;
  - `custom`: instrução e "Fiz", abrindo o link se houver;
  - `calendar`: `DropdownMenu` com "Baixar arquivo (.ics)" e "Google Agenda", creditando ao escolher;
  - campos desabilitados no preview.
- [X] T030 [US2] Repassar o `entryValue` do cartão para o `complete-entry` e tratar os novos `code` no estado da tarefa em `frontend/src/Services/entryMethodState.ts` e no fluxo da página pública (`frontend/src/Contexts/PublicCampaignContext.tsx` ou equivalente)
- [X] T031 [P] [US2] Textos em `frontend/public/locales/{pt,en,es}/translation.json`:
  - `cta` dos tipos 6, 7, 8, 22 e 49;
  - rótulos e dicas dos campos novos do construtor;
  - erros `WRONG_CODE`, `TOO_MANY_ATTEMPTS` (com minutos), `INVALID_ANSWER` e `INVALID_WALLET`;
  - opções da agenda.
- [X] T032 [US2] Testes Vitest:
  - validação por tipo;
  - `EntriesStep` com os campos por tipo e o código mascarado e oculto no resumo;
  - cartões de pergunta, código e carteira enviando `entryValue` e mostrando os erros;
  - personalizada com "Fiz";
  - agenda gerando um `.ics` válido e a URL do Google.

  Arquivos: `frontend/src/test/entryMethodValidation.test.ts`, `frontend/src/test/entriesStepAnswers.test.tsx`, `frontend/src/test/entryAnswerCards.test.tsx` e `frontend/src/test/calendarLinks.test.ts`.

**Checkpoint**: US1 e US2 funcionam. O código secreto não aparece no HTML nem no GraphQL público.

---

## Phase 5: User Story 3 - Organizador vê as respostas (Priority: P2)

**Goal**: a lista de participantes mostra as respostas guardadas por participante.

**Independent Test**: com dois participantes que responderam a pergunta bônus, o modal de cada um
mostra a resposta identificada pela tarefa, e uma resposta com `<script>` aparece como texto.

### Backend (US3)

- [X] T033 [P] [US3] Criar `EntryAnswerInfo { ClientId, EntryId, EntryType, EntryTitle, Value, CompletedAt }` em `backend/Viralt.DTO/Campaign/EntryAnswerInfo.cs`
- [X] T034 [US3] Implementar `GetAnswersAsync(campaignId, userId)`: verifica o dono (senão `null` → 404) e faz o join de `client_entries` com as tarefas da campanha, filtrando `entryType ∈ AnswerTypes` e `entry_value` preenchido, ordenado por cliente e `completedAt`. Arquivo: `backend/Viralt.Domain/Services/ClientService.cs` (ou `EntryAnswerService.cs` novo, com a interface em `backend/Viralt.Domain/Interfaces/` e o registro em `backend/Viralt.Application/Startup.cs`)
- [X] T035 [US3] Adicionar `GET api/Client/answers/{campaignId}` (`[Authorize]`, `User.GetUserId()`, 404 para outro dono) em `backend/Viralt.API/Controllers/ClientController.cs`
- [X] T036 [US3] Testes xUnit (`qa-developer`):
  - o dono vê as respostas;
  - outro dono recebe 404;
  - os tipos sem resposta (link, 6, 49) e os valores nulos ficam fora;
  - as tentativas erradas de código não aparecem.

  Arquivos: `backend/Viralt.Tests/Domain/Services/EntryAnswersTests.cs` e `backend/Viralt.Tests/API/ClientControllerAnswersTests.cs`.

### Frontend (US3)

- [X] T037 [P] [US3] Adicionar o tipo `EntryAnswerInfo` em `frontend/src/types/client.ts` e `getAnswers(campaignId)` (`GET api/Client/answers/{id}`, `getHeaders(true)`) em `frontend/src/Services/clientService.ts`
- [X] T038 [US3] Adicionar a coluna "Respostas" (contagem + botão) e o modal D4 (`Components/ui/Modal`, respostas agrupadas por tarefa, texto puro sem `dangerouslySetInnerHTML`, "Sem resposta") em `frontend/src/Pages/ParticipantListPage/index.tsx` (modal em `frontend/src/Pages/ParticipantListPage/AnswersModal.tsx`)
- [X] T039 [P] [US3] Textos do modal e da coluna em `frontend/public/locales/{pt,en,es}/translation.json`
- [X] T040 [US3] Teste Vitest do modal: respostas agrupadas, "Sem resposta" e `<script>` exibido como texto, em `frontend/src/test/participantAnswers.test.tsx`

**Checkpoint**: as três histórias funcionam de forma independente.

---

## Phase 6: Polish & validação

- [X] T041 Rodar `dotnet test backend/Viralt.Tests`, `npm test` e `npm run build` em `frontend/` e registrar os totais em `specs/008-simple-entry-methods/validation.md`
- [X] T042 Subir o Docker (WSL2, `DB_PORT=5433`, `DB_MIGRATE_ON_STARTUP=true`, `--build`), confirmar a migration `AddEntryEventDates` e executar o roteiro do `specs/008-simple-entry-methods/quickstart.md` (construtor, participante, organizador), registrando o resultado de cada passo em `specs/008-simple-entry-methods/validation.md`
- [X] T043 Verificar que o código secreto não aparece no HTML da página pública nem na resposta do GraphQL `campaign(slug)` (SC-003) e que 31 chamadas por minuto ao `complete-entry` devolvem 429; registrar em `specs/008-simple-entry-methods/validation.md`
- [X] T044 axe com 0 violações A/AA no modal "Escolher ação", na página pública com os cartões de link e de resposta e no modal de respostas, a 375 e a 1280 px, nos temas claro e escuro (harness do scratchpad); registrar em `specs/008-simple-entry-methods/validation.md`
- [X] T045 [P] `analyst`: atualizar `docs/METODOS_DE_PONTUAR.pt-BR.md` (mapa dos 4 níveis, as 40 ações novas, campos por tipo, códigos de recusa, limite de tentativas, rate limit `entry`, endpoint `answers`) e o README
- [X] T046 Atualizar o bullet "Entry methods" do `CLAUDE.md`: 41 tipos habilitados (`LinkTypes`/`AnswerTypes`), código secreto privado, endpoint `answers` e policy `entry`

---

## Dependencies & Execution Order

- **Setup (T001–T002)**: sem dependências.
- **Foundational**:
  - T003–T005 (ux-designer) rodam em paralelo com T006 (dotnet-developer);
  - T007 (gate) depende de T003–T005.
- **US1 (T008–T017)**: depende de T006 e T007.
- **US2 (T018–T032)**:
  - depende de T006 e T007;
  - no backend, depois de T008–T009, porque usa os mesmos arquivos do validador e do serviço;
  - no frontend, depois de T011–T014, pelos mesmos arquivos de catálogo, validação e `EntriesStep`.
- **US3 (T033–T040)**: o backend depende só de T006 (`AnswerTypes`); os dados reais vêm de US2.
- **Polish (T041–T046)**: depois das histórias desejadas.

### Ordem por agente (plano)

1. `ux-designer` (T003–T005) em paralelo com `dotnet-developer` (T006, T008, T009, T018–T021, T033–T035).
2. Sessão principal: gate T007.
3. `qa-developer`: T010, T022 e T036.
4. `react-developer`: T011–T017, T023–T032 e T037–T040.
5. Sessão principal: T041–T044 e T046.
6. `analyst`: T045.

### Dentro de cada história

Tipos → serviços/validação → UI → i18n → testes. Tarefas no mesmo arquivo rodam em sequência.

## Parallel Example

```text
# Foundational, ao mesmo tempo:
ux-designer:      T003, T004, T005
dotnet-developer: T006

# US2 frontend, ao mesmo tempo (arquivos diferentes):
T023 types/campaignEntry.ts
T028 Services/calendarLinks.ts
T031 locales/*

# US3, ao mesmo tempo:
T033 DTO EntryAnswerInfo
T037 types/client.ts + clientService.getAnswers
T039 locales/*
```

## Implementation Strategy

### MVP (US1)

1. Setup e Foundational (T001–T007).
2. US1 (T008–T017): libera 35 ações só com configuração.
3. **Parar e validar**: campanha com Instagram e YouTube, cumprimento e sem regressão do Visitar
   página.

### Incremental

1. US1 → libera as 35 ações de link.
2. US2 → libera código, pergunta, personalizada, carteira e agenda (o catálogo chega a 41).
3. US3 → o organizador vê as respostas.
4. Polish → validação completa, axe e documentação.

## Notes

- O enum `EntryActionType` nunca muda de valor; só os conjuntos mudam.
- O `entryValue` da tarefa (código secreto) nunca entra em DTO público nem no GraphQL.
- Não fazer commit sem pedido; prefixo `fix:` quando pedido.
