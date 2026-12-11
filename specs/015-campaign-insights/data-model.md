# Data Model: 015-campaign-insights

Nenhuma tabela nova. Uma migration de dados. Os dados de desempenho são calculados na leitura.

## Mudança de dados

| Migration | Efeito |
|---|---|
| `DiscardCampaignLegacyLogo` | `UPDATE campaigns SET logo_image = NULL WHERE logo_image IS NOT NULL;` — descarta o logo legado (decisão P1 = A). `Down` não restaura (dado descartado; documentado). A coluna `campaigns.logo_image` continua existindo, sempre nula, marcada como obsoleta no modelo/DTO. Arquivos S3 dos logos antigos não são apagados. |

Nenhum índice novo: `ix_clients_campaign_referral (campaign_id, referral_token)` atende o filtro por
campanha em `clients`; `ix_client_entries_*` (client_id, entry_id) atende a junção.

## Campanha (existente) — regras alteradas

| Campo | Antes | Depois |
|---|---|---|
| `logoImage` (entrada) | ignorado no insert; preservado no update; copiado no duplicate | ignorado em insert, update e duplicate (sempre grava `null`) |
| `logoImage` (saída) | chave legada | sempre `null` (mantido no contrato por compatibilidade) |
| `logoImageUrl` (REST, GraphQL admin/público) | legado ?? marca | **logo da marca** (ou `null` se a marca não tem logo) |

## CampaignPerformanceInfo (DTO de leitura, novo — `Viralt.DTO/Campaign/`)

| Campo (JSON) | Tipo | Descrição |
|---|---|---|
| `campaignId` | long | |
| `timezone` | string | Fuso IANA usado (o da campanha ou `America/Sao_Paulo`) |
| `from` | string `yyyy-MM-dd` \| null | Primeiro dia da série (null se vazia) |
| `to` | string `yyyy-MM-dd` \| null | Último dia da série |
| `totalParticipants` | int | Participantes válidos (não desqualificados) — soma da série sem o corte de 366 dias |
| `daily` | `DailyRegistrationInfo[]` | Um item por dia de `from` a `to`, ordem crescente, zeros incluídos |
| `entries` | `EntryPerformanceInfo[]` | Todas as tarefas atuais da campanha, ordenadas por retorno |

### DailyRegistrationInfo

| Campo | Tipo | Descrição |
|---|---|---|
| `date` | string `yyyy-MM-dd` | Dia no fuso da campanha |
| `registrations` | int | Novos participantes válidos naquele dia (≥ 0) |

### EntryPerformanceInfo

| Campo | Tipo | Descrição |
|---|---|---|
| `entryId` | long | |
| `title` | string | Título da tarefa |
| `entryType` | int | Tipo (`EntryActionType`) |
| `completions` | int | Conclusões aprovadas (`client_entries.status = 1`) de participantes não desqualificados; tarefas diárias contam cada dia |
| `points` | long | Soma de `entries_earned` dessas conclusões |
| `participants` | int | Participantes distintos com ao menos uma conclusão aprovada |

Ordenação de `entries`: `completions` desc → `points` desc → `sortOrder` asc → `entryId` asc.

## Regras de cálculo

- Participante válido: `clients.campaign_id = X` e `is_disqualified = false` (excluídos não existem).
- Dia de cadastro: `LocalDate(clients.created_at (UTC), fuso da campanha)`.
- Período (`from`..`to`): ver research R2; máximo 366 dias.
- Conclusões: `client_entries` com `status = 1`, `entry_id` pertencente à campanha (não nulo) e
  participante válido. Pendentes (2) e recusadas (3) não contam.
- Acesso: só o dono (`campaigns.user_id = User.GetUserId()`); outro dono ou inexistente → 404.

## Frontend (types)

`types/analytics.ts` ganha `CampaignPerformance`, `DailyRegistration`, `EntryPerformance` (mesmos
nomes camelCase). Lista de campanhas: filtros `q`, `status`, `brand` na URL.
