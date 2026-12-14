# Data Model: feature 018

Sem tabelas, colunas ou migrations novas. Os DTOs abaixo são somente leitura.

## DashboardOverviewInfo (`Viralt.DTO/Dashboard`)

| Campo | Tipo | Regra |
|---|---|---|
| `days` | int | 7, 30 ou 90 |
| `timezone` | string | fuso efetivo (IANA) |
| `from` / `to` | string `yyyy-MM-dd` | período no fuso; `to` = hoje |
| `totals` | `DashboardTotalsInfo` | todo o histórico das campanhas legíveis |
| `periodParticipants` | int | cadastros no período |
| `daily` | `DailyRegistrationInfo[]` (reuso da feature 015) | um item por dia do período, com zeros |
| `entryTypes` | `EntryTypePerformanceInfo[]` | só os tipos com conclusões no período; ordem: conclusões desc → pontos desc → tipo |
| `topCampaigns` | `TopCampaignInfo[]` | até 5 campanhas; ordem: cadastros no período desc → total desc → id |
| `sucesso` / `mensagem` / `erros` | padrão da API | |

## DashboardTotalsInfo

| Campo | Tipo | Regra |
|---|---|---|
| `campaigns` | int | todas as campanhas legíveis |
| `activeCampaigns` | int | status 2 (publicada) |
| `participants` | int | `clients` das campanhas legíveis, sem os desqualificados |
| `points` | long | soma de `clients.total_entries` (não desqualificados) |
| `referrals` | int | `referrals` das campanhas legíveis |
| `views` | long | soma de `campaigns.view_count` |

## EntryTypePerformanceInfo

| Campo | Tipo |
|---|---|
| `entryType` | int (`EntryActionType`) |
| `completions` | int: conclusões aprovadas no período |
| `points` | long |
| `participants` | int: participantes distintos |
| `campaigns` | int: campanhas distintas com esse tipo concluído |

## TopCampaignInfo

| Campo | Tipo |
|---|---|
| `campaignId` | long |
| `title` | string |
| `slug` | string |
| `status` | int |
| `periodParticipants` | int |
| `totalParticipants` | int |

## Estado do wizard (frontend, só na URL)

| Param | Valores | Observação |
|---|---|---|
| `plan` | `basic`, `business`, `enterprise` | ausente com `order` → vem do pedido |
| `step` | `plan`, `payer`, `method`, `payment`, `done` | guarda por `resolveStep` (research R2) |
| `method` | `saved_card`, `credit_card`, `pix`, `boleto` | escolhido no passo `method` |
| `order` | id do pedido | existe depois de gerar a cobrança ou ao pagar um pedido pendente |

Transições: `plan → payer → method → payment → done`. O Voltar refaz o caminho inverso. Um pedido pago leva sempre a `done`. Um pedido expirado ou cancelado volta para `method`, sem `order`.
