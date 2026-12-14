# Data Model: feature 019

Sem tabela nem migration nova.

## Settings
- `Payments:RenewalNoticeDays` (int, padrão 5, mínimo 0).

## DTO (campos novos)
- `SubscriptionInfo.NextChargeOrderId` (long?): renovação pendente que paga a próxima mensalidade.
- `SubscriptionInfo.PendingOrderId`: passa a **excluir** as renovações `upcoming`.
- `OrderInfo.Upcoming` (bool) e `OrderInfo.CanCancel` (bool).
- `PaymentCheckoutInfo.Upcoming` (bool), `PaymentCheckoutInfo.CanCancel` (bool) e `PaymentCheckoutInfo.Kind` (string: subscription, upgrade ou renewal).

## Regras
- `upcoming(order, now)`: `Kind == renewal && PaymentStatus == Pending && DueDate.HasValue && DueDate > now + RenewalNoticeDays`.
- `canCancel(order)`: `PaymentStatus == Pending && Kind != renewal` (o mesmo que `CancelOrderAsync` já aceitava, cartão incluído).
