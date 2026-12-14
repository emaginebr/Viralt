# Tasks: Cobrança de renovação antecipada tratada como próxima cobrança

**Input**: spec.md, plan.md, research.md, data-model.md, contracts/api-billing-changes.md

## Phase 1: Foundational (backend)

- [X] T001 dotnet-developer: adicionar `RenewalNoticeDays` (padrão 5, efetivo ≥ 0) ao settings de pagamentos (o mesmo de `GraceDays`), com o padrão em `backend/Viralt.API/appsettings*.json`, `.env.example`/`docker-compose.yml` e `deploy/k8s/viralt/api-configmap.yaml`, no mesmo formato de `Payments__GraceDays`
- [X] T002 dotnet-developer: criar as regras `IsUpcomingRenewal(order, now)` e `CanCancel(order)` em `backend/Viralt.Domain/Services/BillingService.cs`, e usar `CanCancel` também na validação de `CancelOrderAsync`, mantendo as mensagens atuais
- [X] T003 dotnet-developer: adicionar os campos novos aos DTOs em `backend/Viralt.DTO/Billing/` (`SubscriptionInfo.NextChargeOrderId`; `OrderInfo.Upcoming`/`CanCancel`; `PaymentCheckoutInfo.Kind`/`Upcoming`/`CanCancel`) e preenchê-los nos mapeamentos (`ToCheckout`, listagem de pedidos)

## Phase 2: US1 + US4 – sem alerta falso, dados existentes corrigidos (P1)

- [X] T004 [US1] dotnet-developer: em `BillingService.GetSubscriptionAsync`, tirar as renovações a vencer de `PendingOrderId`; preencher `NextDueDate`, `NextChargeAmount` e `NextChargeOrderId` a partir da renovação pendente, se houver
- [X] T005 [US1] dotnet-developer: atualizar as descrições das tools `billing_subscription_get` e `billing_orders_list` em `backend/Viralt.Mcp/Tools/BillingTools.cs` com os campos novos
- [X] T006 [P] [US1] qa-developer: criar `backend/Viralt.Tests/Domain/Services/BillingEarlyRenewalTests.cs` cobrindo:
  - renovação a vencer fora de `pendingOrderId`, com próxima cobrança vinda dela;
  - dentro da janela, a renovação entra em `pendingOrderId`;
  - `canCancel` por tipo, método e status;
  - `CancelOrderAsync` de renovação continua recusado;
  - `SubscribeAsync` não é bloqueado por renovação

## Phase 3: US2 + US3 – frontend (P1/P2)

- [X] T007 [US1] react-developer: adicionar os campos novos em `frontend/src/types/billing.ts`
- [X] T008 [US1] react-developer: no histórico (`frontend/src/Pages/AccountPlanPage/OrderHistory.tsx`), mostrar o badge "A vencer" quando `upcoming`, com a ação "Pagar adiantado" → `/account/plan/checkout?order={id}`, nunca "Pendente"
- [X] T009 [US2] react-developer: na página do plano (`frontend/src/Pages/AccountPlanPage/`) e no dashboard (`frontend/src/Pages/DashboardPage/BillingAlert.tsx`), mostrar "Sua mensalidade vence em {data}" (variant info) com link de pagamento quando `pendingOrderId` for de renovação dentro da janela; manter os alertas atuais de primeira cobrança e de atraso; mostrar a próxima cobrança com `nextChargeOrderId`
- [X] T010 [US3] react-developer: em `frontend/src/Pages/CheckoutPage/steps/PaymentStep.tsx`, usar `canCancel` do servidor; numa renovação, mostrar o link "Cancelar assinatura" → `/account/plan/cancel`; manter o toast de erro na recusa
- [X] T011 [US3] react-developer: adicionar as chaves i18n em pt, en e es em `frontend/public/locales/{pt,en,es}/translation.json` e os testes Vitest em `frontend/src/test/` (histórico "A vencer", alerta ausente em renovação a vencer, sem "Cancelar cobrança" em renovação)

## Phase 4: Polish

- [X] T012 analyst: atualizar `docs/PLANOS.pt-BR.md` (renovação antecipada, janela de aviso, "A vencer", quem pode cancelar o quê) e a variável `Payments__RenewalNoticeDays` no `CLAUDE.md`
- [X] T013 Rodar `dotnet test` (Viralt.Tests e Viralt.Mcp.Tests), `npm test` e `npm run build`
- [ ] T014 Validação manual pelo quickstart.md (Sandbox) e, depois do deploy, na conta afetada

## Dependencies

- T001 a T003 vêm antes de T004 e T005; T006 vem depois de T004.
- T007 a T011 dependem do contrato, não do código backend, e podem rodar em paralelo com T004 a T006.
- T012 vem depois.
