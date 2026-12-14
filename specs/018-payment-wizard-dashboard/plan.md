# Implementation Plan: Pagamento em wizard sem modais e dashboard com visão geral da conta

**Branch**: `018-payment-wizard-dashboard` | **Date**: 2026-12-13 | **Spec**: [spec.md](spec.md)
**Input**: Feature specification from `/specs/018-payment-wizard-dashboard/spec.md`

## Summary

A feature tem duas partes.

**Pagamento.** Todo o fluxo de plano e pagamento vira páginas com URL própria, sem modais:

- O checkout atual (`/account/plan/checkout`) vira um wizard de 5 passos: plano → pagador → forma → pagamento → conclusão.
- O passo e o contexto ficam em query string (`plan`, `step`, `method`, `order`). Assim, o Voltar do navegador e o recarregamento funcionam.
- As modais da página do plano viram páginas:
  - `PaymentModal`, `ChangeCardModal` e `ChangePlanModal` viram rotas próprias;
  - a modal de pagador vira `/account/plan/payer`;
  - o cancelamento vira `/account/plan/cancel`.
- O backend de cobrança (feature 017) **não muda**.

**Dashboard.** O dashboard (`/admin` → `DashboardPage`) ganha três blocos:

1. Boas-vindas com o primeiro nome.
2. Cartão de plano e limites, alimentado pelo `GET api/Billing/subscription` que já existe e traz `usage` e `limits`.
3. Estatísticas gerais: um endpoint novo, `GET api/Dashboard/overview?days=&tz=`, agrega as campanhas legíveis pelo usuário:
   - totais;
   - série diária;
   - desempenho por tipo de tarefa;
   - top campanhas.

O endpoint novo ganha a ferramenta MCP `dashboard_get_overview` (59 → 60).

**Processo.** O `ux-designer` produz `docs/design/payment-wizard.md`, `docs/design/dashboard.md` e os mockups. O `react-developer` implementa em seguida, sem aguardar aprovação.

## Technical Context

**Language/Version**: C# / .NET 8 (backend); TypeScript 5 + React 18 (frontend)
**Primary Dependencies**: ASP.NET Core, EF Core 9 (Npgsql), ModelContextProtocol.AspNetCore; Vite 6, Tailwind 4, Radix, react-router 6, i18next. Nenhuma dependência nova: os gráficos reusam `Components/charts/` da feature 015.
**Storage**: PostgreSQL, sem migration. Só leitura de `campaigns`, `clients`, `client_entries`, `campaign_entries` e `referrals`.
**Testing**: xUnit + Moq (`Viralt.Tests`, `Viralt.Mcp.Tests` com `RouteCoverageTests`), Vitest (wizard por URL, ausência de modais, dashboard)
**Target Platform**: cluster Kubernetes (`viralt.site`)
**Project Type**: web app (backend + frontend + MCP)
**Performance Goals**: dashboard completo em até 2 s para até 50 campanhas (SC-006). A agregação roda em poucas consultas agrupadas, sem N+1 por campanha.
**Constraints**:
- sem modais no fluxo de pagamento;
- dados de cartão nunca vão para a URL, o `sessionStorage` ou o `localStorage`;
- o nome do provedor de pagamento nunca aparece ao usuário;
- nenhum dado pessoal de participante no dashboard.
**Scale/Scope**:
- 1 endpoint REST novo e 1 ferramenta MCP;
- cerca de 6 páginas/rotas novas no frontend e o dashboard reescrito;
- 4 modais removidas.

## Constitution Check

| Regra | Situação |
|---|---|
| Skills obrigatórias (`dotnet-architecture` para o serviço/DTO novos; `react-architecture` para service/types) | ✅ previstas nas tarefas |
| Clean Architecture: DTO em `Viralt.DTO/Dashboard`, serviço no Domain, consultas em repositórios genéricos (`Infra.Interfaces` sem modelos de domínio) | ✅ data-model.md |
| Acesso sempre por `IAccessService` (`ReadableOwnerIds`), sem PII de participantes | ✅ contracts/api-dashboard.md |
| Regra MCP: endpoint novo de organizador → ferramenta + `ToolRouteMap` | ✅ `dashboard_get_overview` (contracts/mcp-tools.md) |
| Frontend: Tailwind + tokens + `Components/ui/`, i18n pt/en/es, ícones FontAwesome, sem paleta ad-hoc | ✅ |
| Agentes: `ux-designer` (design), `react-developer` (frontend), `dotnet-developer` (backend), `qa-developer` (testes), `analyst` (docs) | ✅; o usuário dispensou a aprovação do layout |
| Commits `fix:` (GitVersion) | ✅ |

Nenhuma violação. A seção Complexity Tracking não se aplica.

**Re-check pós-design**: ✅. O design não adiciona tabelas, dependências ou serviços externos.

## Project Structure

### Documentation (this feature)

```text
specs/018-payment-wizard-dashboard/
├── plan.md  research.md  data-model.md  quickstart.md
├── contracts/ (api-dashboard.md, ui-routes.md, mcp-tools.md)
└── tasks.md (/speckit.tasks)
```

### Source Code (repository root)

```text
backend/
├── Viralt.DTO/Dashboard/              DashboardOverviewInfo (+ DailyRegistrationInfo reusado, EntryTypePerformanceInfo, TopCampaignInfo)
├── Viralt.Domain/Interfaces/Services/ IDashboardOverviewService
├── Viralt.Domain/Services/            DashboardOverviewService (usa CampaignTimeZone, IAccessService)
├── Viralt.Infra.Interfaces/Repository/ novos métodos agregados (owners + período) nos repositórios de Client/CampaignEntry/Campaign
├── Viralt.Infra/Repository/           implementações (GroupBy no banco)
├── Viralt.Application/Startup.cs      DI
├── Viralt.API/Controllers/            DashboardController (GET api/Dashboard/overview)
├── Viralt.Mcp/Tools/                  DashboardTools (dashboard_get_overview) + ToolRouteMap
├── Viralt.Tests/Domain/Services/      DashboardOverviewServiceTests
└── Viralt.Mcp.Tests/                  contagem 60 ferramentas

frontend/src/
├── types/dashboard.ts  Services/dashboardService.ts
├── Pages/DashboardPage/               index + WelcomeHeader, PlanLimitsCard, OverviewStats, DailyChart (Components/charts),
│                                      EntryTypeTable, TopCampaigns, PeriodSelector
├── Pages/CheckoutPage/                wizard por URL: useCheckoutWizard (step/plan/method/order na query),
│                                      steps/PlanStep, PayerStep, MethodStep, PaymentStep, DoneStep; CheckoutStepper (5 passos)
├── Pages/AccountPlanPage/             remove PaymentModal, ChangeCardModal, ChangePlanModal, modal do pagador
├── Pages/PlanChangePage/              /account/plan/change (escolha + confirmação de downgrade/cancelamento)
├── Pages/CardChangePage/              /account/plan/card (wizard cartão → concluído)
├── Pages/PayerEditPage/               /account/plan/payer
├── Pages/CancelSubscriptionPage/      /account/plan/cancel
├── App.tsx                            rotas novas em RequireAuth
└── locales pt/en/es

docs/design/  payment-wizard.md, dashboard.md, mockups/payment-wizard.html, mockups/dashboard.html (ux-designer)
docs/         PLANOS.pt-BR.md (fluxo sem modais), DESEMPENHO.pt-BR.md (visão geral), MCP.pt-BR.md (60 ferramentas) (analyst)
CLAUDE.md     rotas do painel e contagem MCP
```

**Structure Decision**: web app existente. Nenhum projeto novo e nenhuma migration.

## Ordem de execução (agentes)

1. `ux-designer`: specs e mockups do wizard, das páginas de ação e do dashboard (contracts/ui-routes.md como base).
2. Em paralelo com o passo 1, o `dotnet-developer` cria o endpoint `api/Dashboard/overview`, o serviço e a ferramenta MCP. Depois o `qa-developer` cria os testes.
3. `react-developer`: implementa a partir das specs do passo 1, sem aguardar aprovação, consumindo o contrato do endpoint.
4. `analyst`: atualiza a documentação. Eu atualizo o `CLAUDE.md`.

## Complexity Tracking

Sem violações.
