# Contrato: MCP (59 ferramentas)

Novas (só leitura, Business/Enterprise, como todo o MCP):

| Ferramenta | Rota | Descrição |
|---|---|---|
| `billing_plans_list` | `GET api/Billing/plans` | planos, preços e limites |
| `billing_subscription_get` | `GET api/Billing/subscription` | plano efetivo, próxima cobrança, uso × limites |
| `billing_orders_list` | `GET api/Billing/orders` | histórico de pagamentos (skip/take) |

`ToolRouteMap.Excluded` (pagamento só no painel, sessão interativa): `GET api/Billing/plan/preview`,
`POST/DELETE api/Billing/subscription`, `PUT api/Billing/plan`, `PUT api/Billing/subscription/card`,
`GET/PUT api/Billing/profile`, `GET/DELETE api/Billing/saved-card`, `GET api/Billing/orders/{id}/payment`,
`GET api/Billing/orders/{id}/boleto.pdf`, `POST api/Billing/orders/{id}/cancel`,
`POST api/webhooks/payments`.

Mudanças: o cliente MCP repassa 403 `PLAN_LIMIT_REACHED` (inclusive `limit: mcp` na autenticação) com
a mensagem; textos que dizem "campaigns are unlimited" / limite fixo de marcas (`Program.cs`,
`BrandTools.cs`) passam a citar os limites do plano; `entry_types_catalog` informa quais tipos exigem
plano pago.
