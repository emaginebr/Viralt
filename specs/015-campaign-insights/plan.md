# Implementation Plan: Filtro por marca, logo da marca e página da campanha com desempenho

**Branch**: `015-campaign-insights` | **Date**: 2026-12-11 | **Spec**: [spec.md](spec.md)
**Input**: Feature specification from `/specs/015-campaign-insights/spec.md`

## Summary

Três entregas sobre a base da feature 014:

1. **Desempenho da campanha** (P1): novo `GET api/Campaign/performance/{campaignId}` (dono) que
   calcula, no fuso da campanha, os novos participantes por dia (zeros incluídos) e o retorno de
   cada tarefa (conclusões aprovadas, pontos, participantes distintos), mais a ferramenta MCP
   `campaign_get_performance`. A página `/campaigns/:id` ganha dois gráficos próprios (SVG +
   Tailwind, sem biblioteca) com tabela acessível.
2. **Prévia na página da campanha** (P2): mesma prévia do construtor (`buildPreviewModel` +
   `CampaignPreview`) na mesma posição (coluna direita 399/301 px por container query; botão no
   estreito), a partir da campanha salva via mapeamento extraído do construtor.
3. **Filtro por marca** (P2) na lista (servidor, `where brandId`; filtros na URL) e no MCP
   `campaigns_list` (`brandId`).
4. **Logo só da marca** (P3): leitura sempre do logo da marca (REST, GraphQL, frontend), escrita do
   logo legado eliminada (insert/update/duplicate) e migration que zera `campaigns.logo_image`.

## Technical Context

**Language/Version**: C# / .NET 8 (backend); TypeScript 5 + React 18 (frontend)
**Primary Dependencies**: ASP.NET Core, EF Core 9 (Npgsql), HotChocolate 14.3, ModelContextProtocol.AspNetCore; Vite 6, Tailwind 4, Radix, i18next — nenhuma dependência nova
**Storage**: PostgreSQL — sem tabela nova; migration de dados `DiscardCampaignLegacyLogo`
**Testing**: xUnit + Moq (`Viralt.Tests`, `Viralt.Mcp.Tests`), Vitest + Testing Library (`frontend/src/test`)
**Target Platform**: cluster Kubernetes (API, MCP, frontend nginx)
**Project Type**: web application (backend + frontend) + servidor MCP
**Performance Goals**: página da campanha utilizável em ≤ 2 s com 10.000 participantes / 6 meses (SC-003); endpoint de desempenho ≤ 300 ms nesse volume
**Constraints**: dono apenas (404 para outros); fuso da campanha; série ≤ 366 dias; gráficos com tokens do tema e WCAG AA; prévia sem requisições
**Scale/Scope**: até ~10 mil participantes e ~30 tarefas por campanha; até 10 marcas por conta

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Princípio | Situação |
|---|---|
| I. Skills obrigatórias | `dotnet-architecture` (DTOs `CampaignPerformanceInfo`, serviço de domínio, método novo no repositório, DI, migration), `react-architecture` (types/service de desempenho no padrão fetch), `dotnet-test` via `qa-developer`, `dotnet-graphql` (filtro `brandId` e extensão de logo). Sem auth nova, sem e-mail/S3 novos. ✅ |
| II. Regras gerais | Sem secrets; sessão principal só edita `specs/` e `CLAUDE.md`; commits `fix:`. ✅ |
| III. Estrutura | Backend em `backend/`, telas em `frontend/`, design em `docs/design/`, docs em `docs/`; DTO ↔ types camelCase iguais. ✅ |
| IV. Agentes | `ux-designer` (`docs/design/campaign-detail.md`: layout com prévia, dois gráficos, filtro de marca) → `dotnet-developer` (endpoint, serviço, repositório, GraphQL, logo, migration, MCP) → `react-developer` (gráficos, página, lista, logo) → `qa-developer` (testes) → `analyst` (docs) → `devops-engineer` (deploy; sem manifesto novo). ✅ |
| V. Backend | `[Authorize]`, dono por `User.GetUserId()`, respostas com `sucesso/mensagem/erros`, repositório genérico, `timestamp without time zone` em UTC, regra MCP de rota nova com ferramenta + `ToolRouteMap`. ✅ |
| VI. Frontend | Componentes de `Components/ui/`, sem biblioteca de UI/gráfico fora do padrão, tokens do tema, i18n pt/en/es, container queries, WCAG AA (tabela equivalente, foco). ✅ |
| VII. Deploy | Migration aplicada por `MigrateOnStartup`; nenhum manifesto alterado. ✅ |

Sem violações → Complexity Tracking vazio. Re-check pós-design: ✅ (migration só de dados, sem
mudança de schema; endpoint novo com ferramenta MCP; gráficos sem dependência).

## Project Structure

### Documentation (this feature)

```text
specs/015-campaign-insights/
├── plan.md
├── research.md          # R1–R8
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── api-performance.md
│   ├── mcp-tools.md
│   └── ui.md
├── checklists/requirements.md
└── tasks.md             # /speckit.tasks
```

### Source Code (repository root)

```text
backend/
├── Viralt.DTO/Campaign/CampaignPerformanceInfo.cs     # + DailyRegistrationInfo, EntryPerformanceInfo
├── Viralt.Domain/Services/CampaignPerformanceService.cs (+ interface em Domain/Interfaces)
├── Viralt.Domain/Utils/CampaignTimeZone.cs             # ResolveTimeZone/LocalDate extraídos de EntryCompletionService (reuso)
├── Viralt.Domain/Services/CampaignService.cs           # logo: leitura = marca; escrita legado = null (insert/update/duplicate)
├── Viralt.Infra.Interfaces/Repository/IClientRepository / ICampaignEntryRepository  # consultas de desempenho
├── Viralt.Infra/Repository/ClientRepository.cs, CampaignEntryRepository.cs
├── Viralt.Infra/Migrations/*_DiscardCampaignLegacyLogo.cs
├── Viralt.Application/Startup.cs                       # DI do serviço
├── Viralt.API/Controllers/CampaignController.cs        # GET performance/{campaignId}
├── Viralt.GraphQL/Types/CampaignImageExtension.cs      # logoImageUrl = marca
├── Viralt.GraphQL/Admin/...                            # brandId filtrável em campaigns (se ainda não for)
├── Viralt.Mcp/Tools/AnalyticsTools.cs (campaign_get_performance), CampaignTools.cs (brandId; sem logoImage), Api/GraphQLQueries.cs, Tools/ToolRouteMap.cs
├── Viralt.Tests/Domain/Services/CampaignPerformanceServiceTests.cs, CampaignBrandTests.cs (logo)
└── Viralt.Mcp.Tests/ (RouteCoverageTests 48, ferramenta nova, brandId)

frontend/src/
├── types/analytics.ts                                  # CampaignPerformance, DailyRegistration, EntryPerformance
├── Services/analyticsService.ts                        # getCampaignPerformance
├── Services/campaignFormMapping.ts                     # campanha salva → estado do formulário (extraído do construtor)
├── Services/campaignService.ts                         # list(take, skip, { brandId })
├── Services/campaignPreviewModel.ts                    # logo = marca
├── Components/charts/DailyBarChart.tsx, RankedBarList.tsx, ChartDataTable.tsx
├── Pages/CampaignDetailPage/ (index.tsx + PerformanceSection.tsx)
├── Pages/CampaignSearchPage/index.tsx                  # filtro marca + filtros na URL
├── Pages/CampaignBuilderPage/ (index.tsx usa campaignFormMapping; AppearanceStep/ReviewStep logo da marca)
├── Pages/PublicCampaignPage, WidgetPage, ConfirmParticipantEmailPage  # logo = logoImageUrl (marca)
├── i18n (pt/en/es) e src/test/*

docs/design/campaign-detail.md (ux-designer); docs/MARCAS.pt-BR.md, docs/MCP.pt-BR.md, docs/DESEMPENHO.pt-BR.md (analyst)
```

**Structure Decision**: aplicação web existente (`backend/` + `frontend/` + `Viralt.Mcp`), sem
projeto novo.

## Complexity Tracking

Sem violações.
