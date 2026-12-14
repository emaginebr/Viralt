# Contrato: mudanças em `api/Billing` (feature 019)

Nenhuma rota nova. Campos novos são aditivos; clientes antigos seguem funcionando.

## GET api/Billing/subscription
- `pendingOrderId` não traz mais renovações a vencer (vencimento > hoje + 5 dias).
- Novo `nextChargeOrderId` (number|null).
- `nextDueDate` e `nextChargeAmount` vêm da renovação já gerada, quando existir.

## GET api/Billing/orders
- Cada item ganha `upcoming` (bool) e `canCancel` (bool).

## GET api/Billing/orders/{id}/payment e respostas de checkout
- Ganham `kind`, `upcoming` e `canCancel`.

## POST api/Billing/orders/{id}/cancel
- Sem mudança: renovação → 400 com a mensagem `CANCEL_RENEWAL`, que o frontend mostra.

## MCP
- `billing_subscription_get` e `billing_orders_list` repassam os campos novos. A descrição das tools é atualizada para mencionar `upcoming`, `canCancel` e `nextChargeOrderId`.
