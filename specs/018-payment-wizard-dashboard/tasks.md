# Tasks: Pagamento em wizard sem modais e dashboard com visão geral da conta

**Input**: Design documents from `specs/018-payment-wizard-dashboard/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/ (api-dashboard.md, mcp-tools.md, ui-routes.md), quickstart.md

**Tests**: estão incluídos porque a constitution exige testes de backend (`qa-developer`) e Vitest para regras de UI críticas. A regra de "sem modais" e a guarda do wizard precisam de testes de regressão.

**Agentes**:
- `ux-designer`: `docs/design/`
- `dotnet-developer`: `backend/`, exceto os testes
- `qa-developer`: `backend/Viralt.Tests` e `backend/Viralt.Mcp.Tests`
- `react-developer`: `frontend/`
- `analyst`: `docs/`

O layout não passa por aprovação (FR-020). O `react-developer` começa assim que a spec de design do `ux-designer` estiver pronta.

## Format: `[ID] [P?] [Story] Description`

## Phase 1: Setup (Design)

**Purpose**: specs de layout e mockups que guiam toda a implementação de frontend (FR-020).

- [x] T001 [P] ux-designer: criar `docs/design/payment-wizard.md` e `docs/design/mockups/payment-wizard.html`.
  - **Wizard** de 5 passos em `/account/plan/checkout` (plano → pagador → forma → pagamento → concluído):
    - stepper desktop/mobile;
    - resumo do pedido lateral (≥ lg) ou acima (< lg);
    - estados de cada passo: PIX/boleto antes e depois de gerar, cartão novo e salvo, processando, recusado, expirado, concluído.
  - **Páginas de ação**: `/account/plan/change` (grade + passo de confirmação de downgrade/cancelamento/desfazer), `/account/plan/card` (2 passos), `/account/plan/payer` e `/account/plan/cancel`, cada uma com breadcrumb e "Voltar para meu plano".
  - Base: `specs/018-payment-wizard-dashboard/contracts/ui-routes.md`, `docs/design/pricing.md`, `docs/design/account-plan.md` e os tokens de `docs/design/tokens.md`.
  - **Restrição**: nada de modais nem diálogos.
- [x] T002 [P] ux-designer: criar `docs/design/dashboard.md` e `docs/design/mockups/dashboard.html`.
  - **Blocos, na ordem**:
    1. boas-vindas (com e sem campanhas);
    2. alerta de cobrança;
    3. card de plano e limites (barras com estados normal ≥80% e 100%; "Ilimitado"; recursos incluídos ou indisponíveis com o plano necessário);
    4. estatísticas gerais (seletor 7/30/90, cartões de totais, gráfico diário no padrão de `Components/charts`, tabela por tipo de tarefa, top 5 campanhas);
    5. atalhos.
  - **Estados**: skeleton, vazio e erro parcial.
  - **Layout** responsivo de 1, 2 e 3 colunas.
  - Base: `contracts/ui-routes.md` e `docs/design/campaign-page-layout.md` (padrão de gráficos da feature 015).
- [x] T003 Atualizar `docs/design/README.md`, o índice das specs de design, com `payment-wizard.md` e `dashboard.md`. Depende de T001 e T002.

---

## Phase 2: Foundational (Backend do dashboard)

**Purpose**: o contrato `GET api/Dashboard/overview`, consumido pela US4. Roda em paralelo com a Phase 1.

- [X] T004 [P] dotnet-developer: criar os DTOs (data-model.md), com camelCase e `sucesso/mensagem/erros` na raiz:
  - em `backend/Viralt.DTO/Dashboard/`: `DashboardOverviewInfo.cs`, `DashboardTotalsInfo.cs`, `EntryTypePerformanceInfo.cs` e `TopCampaignInfo.cs`;
  - reusar `DailyRegistrationInfo` de `Viralt.DTO/Campaign`.
- [X] T005 dotnet-developer: adicionar às interfaces genéricas de repositório (`backend/Viralt.Infra.Interfaces/Repository/`) os métodos agregados por owners e período, sem tipos de domínio (research R5):
  - totais;
  - cadastros `(campaignId, createdAt)` desde uma data UTC;
  - conclusões aprovadas por tipo no período, sem desqualificados e sem pendente/rejeitado;
  - títulos e slugs por ids.

  Implementar em `backend/Viralt.Infra/Repository/` com `GroupBy` no banco.
- [X] T006 dotnet-developer: criar `backend/Viralt.Domain/Interfaces/Services/IDashboardOverviewService.cs` e `backend/Viralt.Domain/Services/DashboardOverviewService.cs`.
  - **Owners**: `IAccessService.ReadableOwnerIds(userId)`.
  - **Período**:
    - `days` aceita 7, 30 ou 90; outro valor dá `DomainValidationException` com code `INVALID_PERIOD`;
    - o fuso vem de `CampaignTimeZone`, com o padrão quando o informado for inválido;
    - `daily` tem zeros preenchidos.
  - **Ordenação**: `entryTypes` por conclusões desc, depois pontos desc, depois tipo; `topCampaigns` (até 5) por cadastros no período desc, depois total desc, depois id.
  - Registrar no DI em `backend/Viralt.Application/Startup.cs`.
- [X] T007 dotnet-developer: criar `backend/Viralt.API/Controllers/DashboardController.cs` com `GET api/Dashboard/overview?days=&tz=`.
  - `[Authorize]`, usuário via `User.GetUserId()`.
  - `INVALID_PERIOD` dá 400 com `code`, no padrão dos outros controllers.
  - Contrato em `contracts/api-dashboard.md`.
- [X] T008 dotnet-developer: criar a ferramenta MCP `dashboard_get_overview` em `backend/Viralt.Mcp/Tools/DashboardTools.cs`. Pode ficar em `AnalyticsTools.cs` se já agrupa o dashboard.
  - Parâmetros `days` e `timezone`, read-only.
  - Constante `DASHBOARD_OVERVIEW` em `backend/Viralt.Mcp/Api/ApiRoutes.cs`.
  - Entrada em `backend/Viralt.Mcp/Tools/ToolRouteMap.cs`.
- [X] T009 [P] qa-developer: criar `backend/Viralt.Tests/Domain/Services/DashboardOverviewServiceTests.cs`, cobrindo:
  - período 7/30/90 e `INVALID_PERIOD`;
  - zeros preenchidos;
  - virada de dia no fuso;
  - owners legíveis (o membro de time vê as campanhas do dono; um estranho não vê);
  - exclusão de desqualificados e de pendente/rejeitado;
  - ordenações e limite de 5 no top;
  - conta sem campanhas.
- [X] T010 [P] qa-developer: atualizar a contagem de ferramentas MCP de 59 para 60 em `backend/Viralt.Mcp.Tests/` e garantir que `RouteCoverageTests` passa. Rodar `dotnet test Viralt.Tests` e `dotnet test Viralt.Mcp.Tests`.

**Checkpoint**: endpoint e MCP prontos e testados.

---

## Phase 3: User Story 1 - Wizard de assinatura (Priority: P1) 🎯 MVP

**Goal**: assinar ou trocar de plano num wizard de 5 passos, com estado na URL.

**Independent Test**: seguir quickstart.md §1, que cobre Voltar, F5 sem nova cobrança, passo adiantado corrigido e conclusão.

- [X] T011 [P] [US1] react-developer: criar `frontend/src/Pages/CheckoutPage/wizardState.ts` (research R1 e R2):
  - tipos `WizardStep`/`WizardMethod`;
  - `parseWizardParams(searchParams)`;
  - função pura `resolveStep(requested, context)`.
- [X] T012 [P] [US1] react-developer: criar o teste `frontend/src/test/checkoutWizardState.test.ts`, cobrindo cada regra de `resolveStep`:
  - sem plano;
  - sem perfil;
  - sem método;
  - pagamento sem pedido;
  - pedido pago leva a `done`;
  - pedido expirado volta para `method`.
- [X] T013 [US1] react-developer: criar o hook `frontend/src/Pages/CheckoutPage/useCheckoutWizard.ts`.
  - Lê e escreve `plan`, `step`, `method` e `order` via `useSearchParams`: avançar usa push, corrigir usa replace.
  - Carrega planos, preview, perfil do pagador, cartão salvo e o pedido (`orders/{id}/payment`) a partir de `BillingContext`.
  - Não guarda dados de cartão fora do estado local.
- [X] T014 [US1] react-developer: refazer `frontend/src/Pages/CheckoutPage/CheckoutStepper.tsx` com 5 passos, `aria-current="step"` e passos concluídos clicáveis só para trás, conforme `docs/design/payment-wizard.md`.
- [X] T015 [P] [US1] react-developer: criar `frontend/src/Pages/CheckoutPage/steps/PlanStep.tsx` (plano, preview, "Trocar plano" → `/account/plan/change`) e `steps/PayerStep.tsx` (reusa `Components/billing/PayerForm`; com perfil válido, mostra o resumo com "Editar").
- [X] T016 [P] [US1] react-developer: criar `frontend/src/Pages/CheckoutPage/steps/MethodStep.tsx`, com as opções cartão salvo, novo cartão, PIX e boleto. Nada é cobrado neste passo.
- [X] T017 [US1] react-developer: reescrever `frontend/src/Pages/CheckoutPage/PaymentStep.tsx` como `steps/PaymentStep.tsx` (research R3):
  - **Cartão novo**: `CreditCardForm` + Pagar.
  - **Cartão salvo**: confirmação + Pagar.
  - **PIX/boleto**:
    - o botão "Gerar" chama `subscribe` e faz `replace` com `order={id}`;
    - em seguida mostra `OrderPaymentView` com polling;
    - o pagamento confirmado leva a `done`.
  - "Cancelar cobrança" para pedido pendente.
  - Erros por `billingErrors.ts` (`payment_refused`, `subscription_pending` etc.).
- [X] T018 [P] [US1] react-developer: criar `frontend/src/Pages/CheckoutPage/steps/DoneStep.tsx`, com o novo plano, a próxima renovação, "Ir para o painel" e "Ver meu plano".
- [X] T019 [US1] react-developer: reescrever `frontend/src/Pages/CheckoutPage/index.tsx` para orquestrar o wizard com `useCheckoutWizard`, `CheckoutStepper`, os passos e o `OrderSummary` (lateral ou acima).
  - Foco no título a cada troca de passo.
  - `?order={id}` sem `plan` entra em `payment`.
  - Remover o código de passo em estado local.
- [X] T020 [US1] react-developer: adicionar as chaves i18n do wizard em `frontend/public/locales/{pt,en,es}/`, nos arquivos de tradução existentes.

**Checkpoint**: assinatura completa pelo wizard.

---

## Phase 4: User Story 2 - Nenhuma ação de pagamento em modal (Priority: P1)

**Goal**: toda ação de `/account/plan` abre em página ou rota própria.

**Independent Test**: seguir quickstart.md §2: nenhum `role="dialog"` em nenhuma ação e o Voltar do navegador funciona.

- [X] T021 [P] [US2] react-developer: criar `frontend/src/Pages/PlanChangePage/index.tsx` (`/account/plan/change?plan=&step=confirm`).
  - Grade de planos com `PlanCard` e o plano atual marcado.
  - Upgrade leva ao wizard `/account/plan/checkout?plan=x&step=plan`.
  - Downgrade, `free` ou desfazer levam ao passo de confirmação na mesma página, com a data de vigência; confirmar chama `changePlan`.
  - O conteúdo vem do `ChangePlanModal.tsx` atual.
- [X] T022 [P] [US2] react-developer: criar `frontend/src/Pages/CardChangePage/index.tsx` (`/account/plan/card?step=card|done`).
  - Reusa `CreditCardForm` e o titular, a partir do `ChangeCardModal.tsx` atual.
  - Ao concluir, volta para `/account/plan` com um toast.
- [X] T023 [P] [US2] react-developer: criar `frontend/src/Pages/PayerEditPage/index.tsx` (`/account/plan/payer?return=`).
  - Reusa `PayerForm`.
  - Ao salvar, navega para `return`, que só aceita caminhos internos `/account/plan...` e por padrão é `/account/plan`.
- [X] T024 [P] [US2] react-developer: criar `frontend/src/Pages/CancelSubscriptionPage/index.tsx` (`/account/plan/cancel`).
  - Explica a vigência e as perdas.
  - "Cancelar assinatura" chama `cancelSubscription` e volta com um toast; "Manter plano" apenas volta.
  - Substitui a confirmação do `CancelSubscriptionSection.tsx`.
- [X] T025 [US2] react-developer: atualizar `frontend/src/Pages/AccountPlanPage/` (`index.tsx`, `PaymentMethodCard.tsx`, `PlanHeroCard.tsx`, `NextChargeCard.tsx`, `OrderHistory.tsx`, `CancelSubscriptionSection.tsx`):
  - botões e links levam às rotas novas;
  - "Pagar" e "Ver cobrança" levam a `/account/plan/checkout?order={id}`;
  - `?plan=x` faz `replace` para `/account/plan/change?plan=x`;
  - excluir `PaymentModal.tsx`, `ChangeCardModal.tsx`, `ChangePlanModal.tsx` e a modal do pagador.
- [X] T026 [US2] react-developer: registrar as rotas `/account/plan/change`, `/account/plan/card`, `/account/plan/payer` e `/account/plan/cancel` dentro de `RequireAuth` em `frontend/src/App.tsx`. Adicionar as chaves i18n (pt/en/es) das páginas novas.
- [X] T027 [US2] react-developer: criar o teste `frontend/src/test/billingNoModals.test.tsx`. Ele renderiza `/account/plan`, aciona cada ação e verifica que não aparece `role="dialog"` e que a rota mudou. Ajustar os testes existentes de AccountPlanPage e Checkout que dependiam das modais.

**Checkpoint**: US1 e US2 completas, com o fluxo de pagamento inteiro sem modais.

---

## Phase 5: User Story 3 - Boas-vindas, plano e limites no dashboard (Priority: P2)

**Goal**: o dashboard mostra a saudação, o plano, a situação da assinatura, os limites com o uso e o alerta de cobrança.

**Independent Test**: seguir quickstart.md §3.1, numa conta Free com 1 campanha: aparece "1 de 1" em destaque e o CTA de upgrade.

- [X] T028 [P] [US3] react-developer: criar `frontend/src/Pages/DashboardPage/WelcomeHeader.tsx`.
  - Mostra o primeiro nome do `useAuth()`.
  - Subtítulo: sem campanhas, CTA "Crie sua primeira campanha"; com campanhas, "X ativas, Y novos participantes nos últimos N dias". Os números vêm da US4 quando ela estiver disponível; sem eles, só as campanhas ativas.
- [X] T029 [P] [US3] react-developer: criar `frontend/src/Pages/DashboardPage/PlanLimitsCard.tsx` com `useBilling()` (`loadSubscription` e `plans`):
  - plano, status e renovação;
  - campanhas, marcas e membros como "X de Y", com barra: ≥80% em warning, 100% em destructive com CTA; `null` aparece como "Ilimitado";
  - time, MCP e Instagram como incluído ou indisponível, com o primeiro plano do catálogo que tem o recurso (research R6);
  - links para "Gerenciar plano" e para upgrade em `/account/plan/change`.
- [X] T030 [US3] react-developer: adicionar o alerta de cobrança no dashboard quando `status` é pending ou overdue, ou quando há `pendingOrderId`. Ele leva a `/account/plan/checkout?order={id}`. Fica em `frontend/src/Pages/DashboardPage/index.tsx`.
- [X] T031 [US3] react-developer: reorganizar `frontend/src/Pages/DashboardPage/index.tsx` na ordem de `docs/design/dashboard.md`, com skeleton por bloco. Adicionar as chaves i18n pt/en/es.

**Checkpoint**: dashboard com boas-vindas, plano e limites.

---

## Phase 6: User Story 4 - Estatísticas gerais no dashboard (Priority: P2)

**Goal**: o dashboard mostra estatísticas consolidadas de todas as campanhas legíveis, no padrão da página da campanha.

**Independent Test**: seguir quickstart.md §3.2 a §3.5: totais iguais à soma por campanha, período 7/30/90, estado vazio e membro de time.

**Depende de**: Phase 2 (endpoint).

- [X] T032 [P] [US4] react-developer: criar `frontend/src/types/dashboard.ts`, espelhando `contracts/api-dashboard.md`, e `frontend/src/Services/dashboardService.ts`.
  - Classe com `handleResponse` e `getHeaders(true)`.
  - `getOverview(days, tz)` envia `Intl.DateTimeFormat().resolvedOptions().timeZone`.
- [X] T033 [P] [US4] react-developer: criar `frontend/src/Pages/DashboardPage/PeriodSelector.tsx` (7/30/90) e `OverviewStats.tsx`, com os cartões: campanhas ativas, participantes, novos no período, pontos, indicações e visualizações.
- [X] T034 [P] [US4] react-developer: criar `frontend/src/Pages/DashboardPage/DailyChart.tsx`, reusando `Components/charts/` com a tabela de dados equivalente.
- [X] T035 [P] [US4] react-developer: criar `frontend/src/Pages/DashboardPage/EntryTypeTable.tsx` (nome do tipo via `Services/entryActionCatalog.ts`) e `TopCampaigns.tsx` (link `/campaigns/{id}`).
- [X] T036 [US4] react-developer: integrar a seção de estatísticas em `frontend/src/Pages/DashboardPage/index.tsx`.
  - Período em estado, padrão 30.
  - Skeleton.
  - Erro parcial com "Tentar novamente", sem esconder US3.
  - Estado vazio com CTA.
  - Alimentar o subtítulo do `WelcomeHeader`.
  - Chaves i18n pt/en/es.
- [X] T037 [US4] react-developer: criar o teste `frontend/src/test/dashboardOverview.test.tsx`, cobrindo boas-vindas, limites (Free "1 de 1" em destaque, "Ilimitado"), troca de período chamando o serviço, estado vazio e erro parcial.

**Checkpoint**: as quatro histórias estão completas.

---

## Phase 7: Polish & Cross-Cutting

- [X] T038 [P] analyst: atualizar a documentação:
  - `docs/PLANOS.pt-BR.md`: fluxo em wizard, rotas novas, sem modais;
  - `docs/DESEMPENHO.pt-BR.md`: visão geral do dashboard e `GET api/Dashboard/overview`;
  - `docs/MCP.pt-BR.md`: `dashboard_get_overview`, 60 ferramentas.
- [X] T039 [P] Atualizar o `CLAUDE.md`:
  - rotas do painel `/account/plan/change|card|payer|cancel`;
  - 60 ferramentas MCP;
  - uma linha da feature 018: wizard por URL, sem modais no pagamento, `api/Dashboard/overview`.
- [X] T040 Rodar `cd frontend && npm test && npm run build` e `cd backend && dotnet build Viralt.sln && dotnet test Viralt.Tests && dotnet test Viralt.Mcp.Tests`.
- [ ] T041 Validação manual pelo quickstart.md §1 a §4 (Sandbox local).

---

## Dependencies & Execution Order

- **Phase 1** (design) e **Phase 2** (backend) rodam em paralelo, porque não dependem uma da outra.
- **US1 e US2** (frontend de pagamento) dependem de T001.
- **US3** depende de T002.
- **US4** depende de T002 e da Phase 2.
- **US2** depende de US1: as ações levam ao wizard (T019 e T026).
- **US3 e US4** são independentes de US1 e US2 e podem seguir em paralelo pelo mesmo `react-developer`, em sequência.
- **Polish** vem depois de todas as histórias.

### Parallel Opportunities

- T001 ∥ T002 ∥ T004–T008 (backend).
- T009 ∥ T010 (qa).
- US1: T011 ∥ T012 ∥ T015 ∥ T016 ∥ T018.
- US2: T021 ∥ T022 ∥ T023 ∥ T024.
- US3: T028 ∥ T029.
- US4: T032 ∥ T033 ∥ T034 ∥ T035.
- T038 ∥ T039.

## Implementation Strategy

1. **MVP**: Phase 1 (T001) + US1. O wizard funciona com o checkout por URL.
2. **US2**: remove as modais restantes. O fluxo de pagamento fica completo, sem modais.
3. **Dashboard**: US3 + US4, com o backend da Phase 2 já pronto em paralelo.
4. **Polish**: docs, testes completos e validação manual.

Agentes: o ux-designer (T001–T002), o dotnet-developer (T004–T008) e, depois, o qa-developer (T009–T010) rodam em paralelo. O react-developer começa US1 a US4 assim que as specs de design ficam prontas, sem aprovação. O analyst faz T038.
