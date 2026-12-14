# Implementation Plan: Cobrança de renovação antecipada tratada como próxima cobrança

**Branch**: `019-fix-early-renewal-charge` | **Date**: 2026-12-14 | **Spec**: [spec.md](spec.md)

## Summary

O provedor gera a renovação do mês seguinte logo após a assinatura. O backend a registra como pedido `renewal` pendente, e isso faz três coisas: `GetSubscriptionAsync` devolve `pendingOrderId`, o painel mostra "Pagamento pendente" e o passo de pagamento oferece "Cancelar cobrança", que o servidor recusa (`CANCEL_RENEWAL`).

A correção é só de **leitura e apresentação**, sem migration. Os dados existentes passam a ser exibidos corretamente assim que a nova versão sobe (US4).

- **Backend**:
  - nova regra `Payments:RenewalNoticeDays` (padrão 5);
  - uma renovação pendente cujo vencimento cai depois de "agora + janela" é **a vencer** (`upcoming`): fica fora do `pendingOrderId`, não gera alerta e alimenta `NextDueDate`, `NextChargeAmount` e o novo `NextChargeOrderId`;
  - `OrderInfo` e `PaymentCheckoutInfo` ganham `upcoming` e `canCancel`, calculados no servidor pela mesma regra que `CancelOrderAsync` aplica.
- **Frontend**:
  - o histórico mostra "Vence em {data}" com a ação "Pagar adiantado";
  - o botão "Cancelar cobrança" depende de `canCancel`; numa renovação, aparece o link "Cancelar assinatura";
  - a página do plano e o dashboard mostram o aviso "Sua mensalidade vence em {data}" quando há `pendingOrderId` de renovação dentro da janela;
  - os textos ficam em pt, en e es.
- **Já está correto e não muda**:
  - o cancelamento da assinatura já cancela as renovações pendentes e apaga a assinatura no provedor (FR-008, `CancelInForceAsync`);
  - um upgrade pago já retira as pendências da assinatura substituída (FR-009, `RetireReplacedAsync`);
  - `SubscribeAsync` só bloqueia por pedidos `subscription` e `upgrade`;
  - o atraso e a carência ficam no `PaymentReconciliationService`, que não muda.

## Technical Context

**Language/Version**: .NET 8 (C#), React 18 + TypeScript (Vite 6, Tailwind 4)
**Primary Dependencies**: EF Core 9, xUnit + Moq, Vitest + Testing Library
**Storage**: PostgreSQL, sem migration
**Testing**: `dotnet test backend/Viralt.Tests`, `dotnet test backend/Viralt.Mcp.Tests`, `npm test`, `npm run build`
**Target Platform**: cluster k8s (produção, `https://viralt.site`)
**Constraints**:
- nome do provedor nunca aparece ao usuário;
- nenhuma modal no fluxo de pagamento (feature 018);
- MCP `billing_subscription_get` e `billing_orders_list` herdam os campos novos, sem rota nova.

## Constitution Check

| Regra | Situação |
|---|---|
| Clean Architecture: regra no Domain (`BillingService`), DTO sem dependência | ✅ |
| Agentes por área: dotnet-developer (backend), qa-developer (testes), react-developer (frontend), analyst (docs) | ✅ |
| Endpoint novo precisa de tool MCP | N/A: não há rota nova |
| Commits `fix:` | ✅ |
| i18n pt/en/es | ✅ |

O ux-designer não participa: a mudança é de rótulos e avisos e reaproveita os componentes `Alert`/`Badge` do design de `account-plan.md` e `payment-wizard.md`.

## Project Structure

```text
backend/
├── Viralt.Domain/Services/BillingService.cs            (classificação upcoming, canCancel, GetSubscription)
├── Viralt.Domain/Services/BillingSettings ou PaymentSettings (RenewalNoticeDays)
├── Viralt.DTO/Billing/{SubscriptionInfo,OrderInfo,PaymentCheckoutInfo}.cs
├── Viralt.Tests/Domain/Services/BillingEarlyRenewalTests.cs (novo)
frontend/src/
├── types/billing.ts
├── Pages/AccountPlanPage/{index,OrderHistory,NextChargeCard,planPageUtils}.tsx
├── Pages/DashboardPage/BillingAlert.tsx
├── Pages/CheckoutPage/steps/PaymentStep.tsx
├── test/ (billing)
└── public/locales/{pt,en,es}/translation.json
docs/PLANOS.pt-BR.md
```
