# Data Model: 017-asaas-plans

Base: `.claude/skills/pagamento-asaas/references/modelo-de-dados.md` (colunas, índices, estados),
com o recurso cobrado = **conta** (`users`) e sem prefixo `app_`. Convenções do projeto: tabelas
`snake_case` plural, PK `bigint` identity `{entity}_id`, `timestamp without time zone`, FKs
`ClientSetNull` `fk_{parent}_{child}`. Migration única `Plans`.

## `users` (colunas novas)

| Coluna | Tipo | Regra |
|---|---|---|
| `plan_key` | `varchar(20)` not null default `'free'` | `free` / `basic` / `business` / `enterprise`; contas existentes → `free` |
| `plan_renews_at` | `timestamp` nulo | fim da cobertura paga; plano efetivo = `plan_key` enquanto `plan_renews_at + GraceDays` > agora |
| `cpf_cnpj` | `varchar(14)` nulo | só dígitos, DV válido; mascarado em respostas e logs |
| `gateway_customer_id` | `varchar(64)` nulo | cliente no provedor (nunca exposto) |

## `subscriptions`

Conforme `app_subscriptions` da skill, com `user_id` (FK `fk_user_subscription`) no lugar do recurso:
`subscription_id`, `user_id`, `plan_key`, `billing_cycle` (`monthly`), `status` (pending, active,
overdue, canceled), `value`, `payment_method`, `gateway_subscription_id`, `current_period_start`,
`current_period_end`, `next_due_date`, `scheduled_plan_key` (downgrade/gratuito agendado),
`cancel_at_period_end`, `created_at`, `updated_at`, `canceled_at`. Uma assinatura não cancelada por
usuário (índice único parcial).

## `orders`

Conforme `app_orders` da skill, com `user_id`: `order_id`, `user_id`, `subscription_id` (nulo),
`kind` (subscription, renewal, upgrade), `plan_key`, `amount`, `payment_method` (pix, boleto,
credit_card), `payment_status` (pending, confirmed, received, overdue, refused, canceled, refunded,
review), `gateway_payment_id` (único parcial), `due_date`, `pix_payload`/`pix_qr_image`,
`boleto_digitable_line`, `applied_at` (aplicação atômica), `apply_at`, `created_at`, `paid_at`.
Índice `(user_id, created_at desc)`. Uma cobrança pendente por usuário/kind (trava de clique duplo).

## `payment_events`

Conforme `app_payment_events`: `payment_event_id`, `gateway_event_id` (único), `event`,
`gateway_payment_id`, `received_at`, `processed_at`, `result`. Sem corpo completo com dados sensíveis.

## `user_saved_cards`

Conforme `app_user_saved_cards`: `saved_card_id`, `user_id` (único), `token_encrypted` (AES-GCM),
`brand`, `last4`, `created_at`. Trocar CPF/CNPJ apaga o cartão.

## Sem tabela

- **Plano**: catálogo em código (`PlanCatalog`).
- **Uso**: calculado na leitura (campanhas/marcas/membros do dono).

## Transições

- `orders.payment_status`: diagrama da skill (`Pending → Confirmed/Received → aplicado`;
  `Pending → Review` se valor diferente; `Overdue`, `Refused`, `Canceled`, `Refunded`).
- `subscriptions.status`: `Pending → Active → Overdue → (pago) Active | (tolerância esgotada) plano
  efetivo free`; `Active → Canceled` (fim do período). Upgrade aplica na confirmação; downgrade em
  `scheduled_plan_key` no fim do período.
- `users.plan_key/plan_renews_at` são atualizados só pela aplicação de pagamento confirmado e pela
  conciliação (troca agendada, cancelamento).

## Remoções

- `Brands:MaxPerUser` / `BrandSettings` e `BRAND_LIMIT_REACHED` → limite do plano.
- `Teams:MaxMembers` / `TEAM_FULL` → time ilimitado nos pagos (config e variáveis removidas de
  appsettings, docker-compose, `.env.example` e configmap).
