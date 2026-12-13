# Contrato: API de planos e pagamentos

Padrão da skill `pagamento-asaas` (`references/api-e-erros.md`) com o recurso = conta logada. Envelope
`{ sucesso, mensagem, erros }` + `code`. Nenhuma rota, campo, código ou mensagem cita o provedor; sem
ids `pay_`/`cus_`/`sub_`, URLs do provedor ou token de cartão nas respostas. Rotas com cartão ou
CPF/CNPJ: `[SensitivePayload]`. Todas exigem e-mail confirmado (feature 016), salvo anônimas.

| Método | Rota | Auth | Descrição |
|---|---|---|---|
| GET | `api/Billing/plans` | anônimo | `{ plans: [{ key, name, price, highlight, limits: { campaigns, brands, team, allSocialActions, mcp, viraltBadge } }], payments: { enabled, methods, minimumChargeBrl } }` (`null` = ilimitado) |
| GET | `api/Billing/subscription` | JWT/PAT | plano efetivo, `planRenewsAt`, `status`, `billingCycle` (sempre `monthly`; só há ciclo mensal), `nextDueDate`, `nextChargeAmount`, `paymentMethod`, `card` (`{ brand, last4, createdAt }` do cartão salvo ou `null`), `scheduledPlanKey`, `cancelAtPeriodEnd`, `overdue` (renovação vencida dentro da tolerância), `pendingOrderId` (pedido aguardando pagamento ou `null`), `usage: { campaigns, brands, members }`, `limits` |
| GET | `api/Billing/plan/preview?planKey=` | JWT | `changeKind` (upgrade/downgrade/same), `listAmount`, `prorationCredit`, `prorationDays`, `totalAmount`, `minimumApplied`, `effectiveAt`, `nextChargeAmount`, `nextChargeDate` |
| POST | `api/Billing/subscription` | JWT interativo, rate limit `payment` | `{ planKey, payment: PaymentInfo }` → `201 PaymentCheckoutInfo` (nova assinatura ou upgrade) |
| PUT | `api/Billing/plan` | JWT interativo, rate limit `payment` | `{ planKey }`: plano mais barato = downgrade agendado para o fim do período; `free` = **cancelar no fim do período** (mesmo efeito de `cancelAtPeriodEnd`); o **plano atual** desfaz a troca agendada ou o cancelamento ("Desfazer" / "Manter assinatura"); plano mais caro → `402 payment_required` |
| DELETE | `api/Billing/subscription` | JWT interativo, rate limit `payment` | cancela; vale até `planRenewsAt` |
| PUT | `api/Billing/subscription/card` | JWT interativo, rate limit `payment` | troca o cartão das próximas cobranças |
| GET | `api/Billing/profile` | JWT interativo | `{ name, cpfCnpj (mascarado) }` |
| PUT | `api/Billing/profile` | JWT interativo, rate limit `payment` | `{ name, cpfCnpj }`; `name` vai para `users.billing_name` (nome do pagador; sem ele vale o nome da conta); trocar CPF/CNPJ apaga o cartão salvo |
| GET / DELETE | `api/Billing/saved-card` | JWT interativo | `{ brand, last4, createdAt }` ou `null` |
| GET | `api/Billing/orders?skip&take` | JWT/PAT | histórico paginado `{ items: [{ orderId, kind, planKey, amount, paymentMethod, status, dueDate, paidAt, createdAt }], hasMore }` |
| GET | `api/Billing/orders/{orderId}/payment` | JWT | situação + dados PIX/boleto (polling) |
| GET | `api/Billing/orders/{orderId}/boleto.pdf` | JWT (autenticado; o painel baixa com o `Authorization` e abre o blob) | PDF servido pela API (proxy), `application/pdf`, `boleto-{orderId}.pdf`, `Cache-Control: private, no-store`; só o dono do pedido (outro → 404). O `boleto.pdfUrl` do checkout aponta sempre para esta rota, nunca para o provedor. Fora do MCP |
| POST | `api/Billing/orders/{orderId}/cancel` | JWT interativo, rate limit `payment` | cancela pedido pendente (renovação: 400) |
| POST | `api/webhooks/payments` | anônimo + header `asaas-access-token` | avisos; token comparado em tempo constante (sem token ou token errado → 401); corpo até 256 KB; idempotente por id do evento; sempre 200 após registrar |

Rate limit `payment` (feature 017, `Viralt.Application/Startup.cs`): **10 requisições por minuto por IP**
nas rotas de escrita da cobrança acima (`POST`/`DELETE subscription`, `PUT plan`, `PUT subscription/card`,
`PUT profile`, `POST orders/{id}/cancel`); acima disso, `429`. Roda antes da autenticação.

`PaymentInfo` / `PaymentCheckoutInfo` / mensagens fixas: como na skill
(`method: pix|boleto|credit_card`, `creditCard{ holderName, number, expiryMonth, expiryYear, ccv }`,
`creditCardHolder{ name, email, cpfCnpj, postalCode, addressNumber, phone }`, `saveCard`, `useSavedCard`).
O campo do titular do cartão é **`creditCardHolder`** (não `holderInfo`); quando a conta ainda não tem
dados de pagador, ele preenche `users.cpf_cnpj` e `users.billing_name`. Só existe o ciclo **mensal**.

## Erros

| HTTP | `code` | Quando |
|---|---|---|
| 400 | — | dado inválido, combinação inválida, abaixo do mínimo |
| 400 | `saved_card_unavailable` | sem cartão salvo |
| 400 | `billing_profile_required` | primeiro PIX/boleto sem CPF/CNPJ do pagador: preencher `PUT api/Billing/profile` antes (no cartão, `creditCardHolder` supre os dados) |
| 409 | `payment_pending` | já existe pedido pendente do mesmo plano e forma (PIX/boleto); o corpo traz o `payment` dele |
| 409 | `subscription_pending` | outra assinatura aguarda o primeiro pagamento (corpo com `pendingOrderId`) ou há um pagamento em andamento |
| 429 | — | rate limit `payment` |
| 402 | `payment_refused` | cartão recusado |
| 402 | `payment_required` | `PUT plan` para plano mais caro |
| 403 | `EMAIL_NOT_CONFIRMED` / `INTERACTIVE_SESSION_REQUIRED` | regras existentes |
| — | — | não há `ACCESS_OWNER_REQUIRED` na cobrança: toda rota age só sobre a conta de quem chama (pedido de outra conta → 404); um membro de time vê e paga apenas o próprio plano |
| 503 | `payments_unavailable` | pagamento desligado (sem chave) |

## Limites do plano (todas as rotas existentes)

403 `{ code: "PLAN_LIMIT_REACHED", limit, current, max, requiredPlan, mensagem }`:

| `limit` | Onde | Mensagem (pt) |
|---|---|---|
| `campaigns` | `api/Campaign/insert`, `duplicate/{id}` (dono = dono da marca) | "Seu plano permite {max} campanha(s). Faça upgrade para criar mais." |
| `brands` | `api/Brand/insert` (substitui `BRAND_LIMIT_REACHED`) | "Seu plano permite {max} marca(s)…" |
| `team` | `api/Team/invite-email`, `invite-link`, `api/TeamInvite/accept`, `accept-pending` (plano do dono) | "O plano Gratuito não inclui time…" |
| `mcp` | `api/AccessToken/insert` e qualquer requisição com token pessoal | "O MCP está disponível nos planos Business e Enterprise." |
| `social` | `api/CampaignEntry/insert|update` com tipo bloqueado no Gratuito (2, 53–57) | "No plano Gratuito, use apenas 'Visitar perfil' no Instagram…" |

Outras mudanças:
- `api/Brand/list`: `max` = limite do plano (`null` ilimitado). `api/Team` (GET): `maxMembers` `null`
  nos pagos e `teamIncluded: bool`. `api/Team/memberships`: cada time ganha `ownerPlan` e
  `suspended: bool` (dono no Gratuito → membro sem acesso).
- GraphQL público `campaign(slug)`: `showViraltBadge: Boolean!`. GraphQL admin `campaigns`/
  `campaignById`: `showViraltBadge`.
- Removidos: `BRAND_LIMIT_REACHED` + `Brands:MaxPerUser` (`BrandSettings`) e `TEAM_FULL` +
  `Teams:MaxMembers`. Os limites vêm só do plano (`PlanCatalog`), sempre `403 PLAN_LIMIT_REACHED`.
- MCP: 59 ferramentas, com 3 leituras novas (`billing_plans_list`, `billing_subscription_get`,
  `billing_orders_list`); as rotas de escrita da cobrança, `plan/preview`, o polling, o PDF do boleto e o
  webhook ficam em `ToolRouteMap.Excluded` (veja `contracts/mcp-tools.md`).

## Configuração e secrets

| Secret (GitHub `production`; local no `.env` com o mesmo nome, valores do Sandbox) | Chave da API |
|---|---|
| `VIRALT_PAYMENT_API_KEY` | `Asaas__ApiKey` |
| `VIRALT_PAYMENT_WEBHOOK_TOKEN` | `Asaas__WebhookToken` |
| `VIRALT_SECRET_ENCRYPTION_KEY` | `Security__SecretEncryptionKey` |

A pipeline (`deploy-prod.yml`) aceita chave de produção (`$aact_prod_…`) ou do Sandbox (`$aact_hmlg_…`, cobranças de teste) e define `Asaas__Environment` a partir dela (o Secret `viralt-api-secrets` recebe `Asaas__Environment`), exige o token do webhook junto com a chave e confere que a chave de cifragem é base64
de 32 bytes. O webhook é cadastrado manualmente no painel do provedor (veja `docs/PLANOS.pt-BR.md`).
