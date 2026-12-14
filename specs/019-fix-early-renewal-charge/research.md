# Research: feature 019

## R1. Causa
- **Fato (código)**: `PaymentApplyService.EnsureSubscriptionOrderAsync` cria um pedido `renewal` pendente para qualquer cobrança nova da assinatura quando ela está Active ou Overdue.
- **Fato (código)**: `BillingService.GetPendingOrderAsync`, sem filtro de tipo, inclui `renewal`. Por isso `GetSubscriptionAsync.PendingOrderId` aponta para a renovação futura, e o `BillingAlert` e a página do plano mostram "Pagamento pendente".
- **Fato (código)**: `CancelOrderAsync` recusa `renewal` (`CANCEL_RENEWAL`), mas o `PaymentStep.canCancelCharge` só olha `status === 'pending'` e o método.
- **Inferência**: o provedor gera a cobrança da mensalidade seguinte com antecedência, logo após a criação ou o pagamento da assinatura mensal. É o "segundo PIX".

## R2. Classificar sem migration
- **Decision**: a classificação é derivada na leitura. `upcoming = kind == renewal && status == pending && dueDate > agora + RenewalNoticeDays`.
- **Rationale**: corrige os dados existentes imediatamente (US4) e não cria estado a sincronizar.
- **Alternatives**: novo status `scheduled` com migration e backfill, rejeitada por ser mais cara e arriscada; ignorar o webhook de cobrança futura, rejeitada porque perderia o pagamento adiantado e a conciliação.

## R3. Janela de aviso
- **Decision**: `Payments:RenewalNoticeDays = 5`, no mesmo objeto de settings de `GraceDays`.
- **Rationale**: cobre o boleto (3 dias) e o PIX (24 h), com folga.

## R4. canCancel no servidor
- **Decision**: `OrderInfo.canCancel` e `PaymentCheckoutInfo.canCancel` usam a mesma função que valida `CancelOrderAsync`: pendente e não renovação (a forma de pagamento não muda, como o servidor já aceitava). O frontend não repete a regra.

## R5. Próxima cobrança
- **Decision**: quando existe uma renovação pendente (upcoming ou não), `NextDueDate` e `NextChargeAmount` vêm dela, e `NextChargeOrderId` aponta para ela, permitindo pagar adiantado. Sem ela, mantém-se a regra atual.
