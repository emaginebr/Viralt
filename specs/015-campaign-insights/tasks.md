# Tasks: Filtro por marca, logo da marca e página da campanha com desempenho

**Input**: Design documents from `/specs/015-campaign-insights/`
**Prerequisites**: plan.md, spec.md, research.md (R1–R8), data-model.md, contracts/ (api-performance.md, mcp-tools.md, ui.md), quickstart.md

**Tests**: incluídos — o projeto exige testes por entrega (`qa-developer`; `RouteCoverageTests` do MCP).

**Agentes**: `ux-designer` → `docs/design/`; `dotnet-developer` → `backend/` (código); `qa-developer` → `backend/Viralt.Tests`, `backend/Viralt.Mcp.Tests`; `react-developer` → `frontend/` (código e `src/test`); `analyst` → `docs/`; sessão principal → `CLAUDE.md`.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: pode rodar em paralelo (arquivos diferentes, sem dependência pendente)
- **[Story]**: US1 desempenho (P1), US2 prévia (P2), US3 filtro por marca (P2), US4 logo da marca (P3)

---

## Phase 1: Setup (Design)

- [X] T001 (ux-designer) Especificar a página da campanha e o filtro de marca em `docs/design/campaign-detail.md` seguindo `specs/015-campaign-insights/contracts/ui.md`: grid por faixa (largo 399 px / médio 301 px / estreito botão "Ver prévia"), ordem das seções, `DailyBarChart` (barras, eixos, rolagem acima de ~60 dias, tooltip por foco/hover, destaque do melhor dia, estados skeleton/vazio/erro), `RankedBarList` (linha por tarefa com ícone do tipo, barra proporcional, valores e detalhe, zeros no fim), tabela equivalente ("Ver como tabela"), tokens do tema (`docs/design/tokens.md`) e contraste WCAG AA; seletor "Marca" na barra de filtros da lista e estado vazio filtrado; bloco de logo do construtor ("logo da marca" + "Alterar na marca")

---

## Phase 2: Foundational (Blocking Prerequisites)

- [X] T002 (dotnet-developer) Extrair `ResolveTimeZone(string)` e `LocalDate(DateTime utc, TimeZoneInfo)` de `backend/Viralt.Domain/Services/EntryCompletionService.cs` (:602, :610) para `backend/Viralt.Domain/Utils/CampaignTimeZone.cs` (estático, mesmo comportamento: fallback `America/Sao_Paulo` → UTC) e fazer `EntryCompletionService` e `EmailNotificationService` (:295) usarem a nova classe; sem mudança de comportamento

**Checkpoint**: `dotnet build` e `dotnet test Viralt.Tests` verdes.

---

## Phase 3: User Story 1 - Desempenho em gráficos (Priority: P1) 🎯 MVP

**Goal**: o organizador vê cadastros por dia e tarefas com mais retorno na página da campanha (API, MCP e UI).

**Independent Test**: quickstart §2 (endpoint/MCP com dados conhecidos, fuso, desqualificado, pendente) e §3 itens 1 e 3 (gráficos e estados vazios).

### Backend

- [X] T003 [P] [US1] Criar `backend/Viralt.DTO/Campaign/CampaignPerformanceInfo.cs` com `CampaignPerformanceInfo` (campaignId, timezone, from, to como `string` `yyyy-MM-dd` ou null, totalParticipants, daily, entries + `Sucesso`/`Mensagem`/`Erros` no padrão das respostas), `DailyRegistrationInfo` (date, registrations) e `EntryPerformanceInfo` (entryId, title, entryType, completions, points, participants), JSON camelCase conforme `specs/015-campaign-insights/data-model.md`
- [X] T004 [P] [US1] Adicionar ao repositório de participantes (interface em `backend/Viralt.Infra.Interfaces/Repository/` e implementação em `backend/Viralt.Infra/Repository/ClientRepository.cs`) `ListCreatedAtByCampaign(long campaignId)` → `IList<DateTime>` só de participantes com `IsDisqualified == false` (projeção de uma coluna, `AsNoTracking`)
- [X] T005 [P] [US1] Adicionar ao repositório de tarefas (`backend/Viralt.Infra.Interfaces/Repository/` + `backend/Viralt.Infra/Repository/CampaignEntryRepository.cs`) `SummarizeApprovedCompletions(long campaignId)` → por `EntryId`: `Completions` (count), `Points` (sum `EntriesEarned`), `Participants` (count distinct `ClientId`), filtrando `Status == 1`, `EntryId` não nulo e da campanha, participante não desqualificado; uma única consulta agrupada (tipo de retorno genérico/DTO simples, sem modelo de domínio na interface)
- [X] T006 [US1] Criar `ICampaignPerformanceService` (`backend/Viralt.Domain/Interfaces/`) e `backend/Viralt.Domain/Services/CampaignPerformanceService.cs`: `Get(long campaignId, long userId)` → null se a campanha não existe ou é de outro dono; série diária conforme research R2 (datas locais via `CampaignTimeZone`, `from`/`to`, zeros, corte de 366 dias mantendo os últimos, `totalParticipants` sem corte; "hoje" via `DbClock.UtcNow()`), `entries` com todas as tarefas atuais da campanha unidas ao resumo de T005 (zeros), ordenadas por completions desc → points desc → sortOrder asc → entryId asc; registrar no DI em `backend/Viralt.Application/Startup.cs`
- [X] T007 [US1] Adicionar `[HttpGet("performance/{campaignId}")]` em `backend/Viralt.API/Controllers/CampaignController.cs` (`[Authorize]`, dono por `User.GetUserId()`, 404 `{"sucesso":false,"mensagem":"Campanha não encontrada."}` quando o serviço devolve null) conforme `contracts/api-performance.md`
- [X] T008 [US1] MCP: ferramenta `campaign_get_performance` (somente leitura, entrada `campaignId`, chama `GET api/Campaign/performance/{campaignId}`, saída sem `sucesso/mensagem/erros`, descrição de `contracts/mcp-tools.md`) em `backend/Viralt.Mcp/Tools/AnalyticsTools.cs` + entrada em `backend/Viralt.Mcp/Tools/ToolRouteMap.cs`

### Testes backend

- [X] T009 [P] [US1] (qa-developer) `backend/Viralt.Tests/Domain/Services/CampaignPerformanceServiceTests.cs`: dias zerados preenchidos; cadastro às 23:30 em São Paulo (02:30 UTC do dia seguinte) conta no dia local; desqualificado fora; campanha encerrada termina no fim; campanha futura sem cadastros → série vazia; sem início usa o primeiro cadastro; corte de 366 dias; tarefas sem conclusão com zeros; ordenação com empate; outro dono → null; fuso inválido → `America/Sao_Paulo`
- [X] T010 [P] [US1] (qa-developer) Testes de repositório/consulta (EF InMemory ou o padrão existente em `backend/Viralt.Tests/Infra/`) para `ListCreatedAtByCampaign` e `SummarizeApprovedCompletions` (pendente/recusado fora, diária conta cada conclusão, participantes distintos, tarefa excluída fora)
- [X] T011 [P] [US1] (qa-developer) `backend/Viralt.Mcp.Tests/`: `RouteCoverageTests` com 48 ferramentas e a rota nova mapeada; teste da ferramenta `campaign_get_performance` (rota chamada, token repassado, 404 vira erro da ferramenta)

### Frontend

- [X] T012 [P] [US1] Tipos `CampaignPerformance`, `DailyRegistration`, `EntryPerformance` em `frontend/src/types/analytics.ts` e `getCampaignPerformance(campaignId)` em `frontend/src/Services/analyticsService.ts` (fetch, `getHeaders(true)`, `handleResponse`)
- [X] T013 [P] [US1] Componentes `frontend/src/Components/charts/DailyBarChart.tsx`, `RankedBarList.tsx` e `ChartDataTable.tsx` conforme `docs/design/campaign-detail.md` (SVG/HTML + Tailwind com tokens, sem biblioteca; barras focáveis com tooltip; tabela equivalente `sr-only` + "Ver como tabela"; rolagem horizontal com o fim visível; datas com `Intl.DateTimeFormat` no idioma)
- [X] T014 [US1] `frontend/src/Pages/CampaignDetailPage/PerformanceSection.tsx` (carrega o desempenho, estados skeleton/vazio/"A campanha começa em …"/erro com "Tentar de novo", subtítulo com total, período e fuso, destaque do melhor dia, ícone do tipo pelo `Services/entryActionCatalog.ts`) e inclusão em `frontend/src/Pages/CampaignDetailPage/index.tsx` após os `StatCard`; textos pt/en/es nos arquivos de i18n
- [X] T015 [P] [US1] Testes em `frontend/src/test/` (`DailyBarChart`, `RankedBarList`, `PerformanceSection`: valores, ordem, zeros, tabela equivalente, estados vazio/erro)

**Checkpoint**: US1 completa e testável sozinha (quickstart §2 e §3.1/§3.3).

---

## Phase 4: User Story 2 - Prévia na página da campanha (Priority: P2)

**Goal**: a página da campanha mostra a prévia idêntica à do construtor, na mesma posição.

**Independent Test**: quickstart §3 itens 1, 2 e 4.

- [X] T016 [US2] Extrair de `frontend/src/Pages/CampaignBuilderPage/index.tsx` (:196-270, `toEntryFormItem`, `toImageValue` e o mapeamento da campanha salva para o estado do formulário) para `frontend/src/Services/campaignFormMapping.ts` (funções puras exportadas) e fazer o construtor usá-las sem mudança de comportamento
- [X] T017 [US2] Na `frontend/src/Pages/CampaignDetailPage/index.tsx`: carregar a campanha completa do dono como o construtor carrega para editar (tarefas, prêmios, marca com perfis) e as redes da marca; montar o modelo com `campaignFormMapping` + `buildPreviewModel(formState, campaign, { brand, networks })`; layout por container query (`hooks/useContainerWidth.ts`): largo `grid-cols-[minmax(0,1fr)_399px]` com `CampaignPreview variant="panel" band="wide"` (já sticky), médio `grid-cols-[minmax(0,1fr)_301px]` com `variant="panel" band="medium"`, estreito botão "Ver prévia" (`variant="button"`) no cabeçalho; manter números, gráficos, atalhos e código de incorporação na coluna principal
- [X] T018 [P] [US2] Testes em `frontend/src/test/`: `campaignFormMapping` (campanha salva → estado igual ao que o construtor produzia), página de detalhe renderiza a prévia em cada faixa e a prévia não chama `publicService` (sem track-view)

**Checkpoint**: US2 testável sozinha.

---

## Phase 5: User Story 3 - Filtro por marca (Priority: P2)

**Goal**: filtrar a lista de campanhas (painel e MCP) por marca.

**Independent Test**: quickstart §4.

- [X] T019 [US3] Garantir que `brandId` é filtrável na consulta admin `campaigns` (`backend/Viralt.GraphQL/Admin/`; ajustar o tipo de filtro se necessário) e adicionar o parâmetro opcional `brandId` (descrição de `contracts/mcp-tools.md`) a `campaigns_list` em `backend/Viralt.Mcp/Tools/CampaignTools.cs` + `backend/Viralt.Mcp/Api/GraphQLQueries.cs` (`CampaignsList` com `brandId: { eq: $brandId }`)
- [X] T020 [P] [US3] (qa-developer) Testes: `where: { brandId: { eq } }` no admin devolve só campanhas da marca e do dono (`backend/Viralt.Tests/GraphQL/`); `campaigns_list` com `brandId` monta a consulta com o filtro (`backend/Viralt.Mcp.Tests/`)
- [X] T021 [US3] `frontend/src/Services/campaignService.ts`: `list(take, skip, { brandId })` aplicando `where: { brandId: { eq: $brandId } }` quando informado (mantendo `CAMPAIGN_LIST_FIELDS`); `frontend/src/Contexts/CampaignContext.tsx` repassa o filtro
- [X] T022 [US3] `frontend/src/Pages/CampaignSearchPage/index.tsx`: seletor "Marca" ("Todas as marcas" + marcas de `useBrand().loadBrands`, oculto com 0 marcas), filtros `q`/`status`/`brand` em `useSearchParams` (preservados ao voltar), troca de marca recarrega a lista no servidor, "Limpar filtros" zera os três, estado vazio "Nenhuma campanha desta marca."; i18n pt/en/es
- [X] T023 [P] [US3] Testes em `frontend/src/test/`: consulta da lista com `brandId`; filtro combinado com busca e status; filtros lidos/escritos na URL; limpar filtros

**Checkpoint**: US3 testável sozinha.

---

## Phase 6: User Story 4 - Logo sempre da marca (Priority: P3)

**Goal**: o logo exibido em toda a campanha é o da marca; o logo legado é descartado.

**Independent Test**: quickstart §1.

- [X] T024 [US4] `backend/Viralt.Domain/Services/CampaignService.cs`: `logoImageUrl` = logo da marca (ou null) e `logoImage` de saída null (:312, :334); insert, update e duplicate gravam `LogoImage = null` sempre (remover o caminho que preserva/copia o legado, :73-75, :92, :110, :125-141); cleanup continua recebendo o logo antigo no update/delete para liberar o arquivo se não houver mais referência
- [X] T025 [US4] `backend/Viralt.GraphQL/Types/CampaignImageExtension.cs`: `logoImageUrl` só pelo logo da marca (`BrandByIdDataLoader`); `logoImage` retorna null; ajustar `backend/Viralt.GraphQL/Public/Types/CampaignPublicType.cs` se deixar de precisar da coluna
- [X] T026 [US4] Migration `DiscardCampaignLegacyLogo` em `backend/Viralt.Infra/Migrations/` (`UPDATE campaigns SET logo_image = NULL WHERE logo_image IS NOT NULL;`, `Down` vazio com comentário) e `[Obsolete]`/comentário no modelo `Campaign.LogoImage` e em `CampaignInfo.LogoImage` (`backend/Viralt.DTO/Campaign/CampaignInfo.cs`: documentar "sempre null; o logo vem da marca")
- [X] T027 [US4] MCP: remover `logoImage` da entrada de `campaign_create`/`campaign_update` e ajustar descrições (logo vem da marca) em `backend/Viralt.Mcp/Tools/CampaignTools.cs` / `ToolInputs.cs`; `backend/Viralt.Mcp/Api/GraphQLQueries.cs` sem `logoImage`
- [X] T028 [P] [US4] (qa-developer) Atualizar `backend/Viralt.Tests/Domain/Services/CampaignBrandTests.cs` (e afins): leitura com legado preenchido devolve o logo da marca; marca sem logo → null; insert/update/duplicate gravam null; GraphQL público/admin `logoImageUrl` = marca; testes MCP das entradas sem `logoImage`; corrigir o comentário "never published" em `CampaignBrandTests.cs:18`
- [X] T029 [US4] Frontend: `frontend/src/Services/campaignPreviewModel.ts` (logo = marca), `Components/CampaignPreview/index.tsx`, `Pages/CampaignBuilderPage/steps/AppearanceStep.tsx` (`BrandLogoBlock` só marca + link "Alterar na marca"), `steps/ReviewStep.tsx`, `CampaignBuilderPage/index.tsx` (não carrega nem envia `logoImage`), `Pages/PublicCampaignPage`, `Pages/WidgetPage`, `Pages/ConfirmParticipantEmailPage` (usar só `logoImageUrl`); remover `logoImage` das consultas em `Services/campaignService.ts` e `Services/publicService.ts`
- [X] T030 [P] [US4] Testes em `frontend/src/test/`: prévia, construtor e página pública mostram o logo da marca; marca sem logo → sem logo com o nome da marca

**Checkpoint**: US4 testável sozinha.

---

## Phase 7: Polish & Cross-Cutting

- [X] T031 [P] (analyst) Docs: `docs/DESEMPENHO.pt-BR.md` (novo: métricas, regras de contagem, fuso, período), `docs/MARCAS.pt-BR.md` (logo só da marca; legado descartado), `docs/MCP.pt-BR.md` (48 ferramentas, `campaign_get_performance`, `campaigns_list.brandId`), `docs/IMAGENS.pt-BR.md` (logo), `docs/campanhas-exemplo/*.md` se citarem logo de campanha, README se listar ferramentas
- [X] T032 Sessão principal: `CLAUDE.md` (MCP 48 ferramentas; desempenho `GET api/Campaign/performance/{id}`; logo só da marca; filtro de marca; prévia na página da campanha)
- [X] T033 Rodar `dotnet build Viralt.sln`, `dotnet test Viralt.Tests`, `dotnet test Viralt.Mcp.Tests` (em `backend/`), `npm test` e `npm run build` (em `frontend/`); corrigir falhas pelo agente responsável
- [X] T034 Validação local do `quickstart.md` §1–§4 (ambiente Docker via WSL2, banco migrado; contar antes/depois quantas campanhas tinham `logo_image`)

---

## Dependencies & Execution Order

- **Setup (T001)** → antes das tarefas de UI (T013, T014, T017, T022, T029).
- **Foundational (T002)** → antes de T006.
- **US1**: T003, T004, T005 em paralelo → T006 → T007 → T008; testes T009–T011 após T006/T008; frontend T012/T013 em paralelo (T012 depende só do contrato) → T014 → T015.
- **US2**: T016 → T017 → T018; independente do backend (usa leituras existentes). Se feita junto com US1, T017 e T014 tocam o mesmo `index.tsx`: fazer em sequência.
- **US3**: T019 → T020; T021 → T022 → T023 (T021 pode começar antes de T019 se `brandId` já for filtrável).
- **US4**: T024, T025, T026, T027 (backend, sequenciais no mesmo agente) → T028; T029 → T030. T029 toca `campaignService.ts` (também T021) e `CampaignBuilderPage/index.tsx` (também T016): sequenciar.
- **Polish** depois das histórias.

### Parallel Opportunities

- Agentes diferentes em paralelo: `dotnet-developer` (US1 backend → US3 backend → US4 backend) enquanto `react-developer` faz US2 e os componentes de gráfico (T013) a partir do contrato.
- `qa-developer` em paralelo ao frontend após cada bloco de backend.

## Parallel Example: User Story 1

```text
dotnet-developer: T003 + T004 + T005 → T006 → T007 → T008
react-developer:  T012 + T013 (a partir de contracts/api-performance.md e docs/design/campaign-detail.md)
qa-developer:     T009 + T010 + T011 (após T008)
```

## Implementation Strategy

1. **MVP**: Setup + Foundational + US1 (gráficos de desempenho + MCP) → validar quickstart §2/§3.
2. **Incremento 2**: US2 (prévia) e US3 (filtro por marca) em paralelo.
3. **Incremento 3**: US4 (logo só da marca + migration de descarte) — mudança visível em páginas publicadas; validar com contagem antes/depois.
4. Polish: docs, CLAUDE.md, testes completos, validação local; deploy só com pedido do usuário.
