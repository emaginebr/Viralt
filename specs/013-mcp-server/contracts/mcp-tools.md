# Contract: servidor MCP (`Viralt.Mcp`)

## Transporte e autenticação

- Endpoint: `POST {base}/mcp` (Streamable HTTP, stateless). `GET /health` → 200 (sem chamar a API).
- Cabeçalho obrigatório `Authorization: Bearer vrt_pat_…`. Sem cabeçalho ou sem o prefixo → **401**
  antes de qualquer chamada à API (`WWW-Authenticate: Bearer`). Token recusado pela API → 401 com a
  mensagem `TOKEN_INVALID` da API.
- Limites: 60 chamadas/min por token → 429 + `Retry-After`; 10 respostas 401 em 1 min por IP → 429 por
  5 min.
- `serverInfo`: `name = "viralt"`, `version` = versão do GitVersion; `instructions` (texto curto em
  inglês) explicando: tudo é da conta do dono do token; ids vêm das ferramentas de listagem; ações
  destrutivas pedem confirmação ao usuário; datas em ISO 8601 UTC; catálogo de tipos de tarefa em
  `entry_types_catalog`.

## Convenções das ferramentas

- Nomes `snake_case` `<área>_<ação>`; descrições e parâmetros em inglês (padrão dos clientes MCP), com
  valores permitidos e exemplos.
- Anotações: `readOnlyHint` nas leituras; `destructiveHint` nas marcadas **D**; `idempotentHint` onde
  aplicável.
- Resultado: `structuredContent` (JSON camelCase igual ao da API) + `content` texto curto. Erro:
  `isError: true`, texto `"{code}: {mensagem}"` e `structuredContent { code, mensagem, erros }`; 404
  da API vira `NOT_FOUND`; 5xx vira `UPSTREAM_ERROR` sem detalhes.
- Listas: `skip` (padrão 0), `take` (padrão 50, máx 200) → `{ items, totalCount, hasMore, nextSkip }`.
- Atualizações com semântica de **patch**: a ferramenta lê o registro atual, aplica só os campos
  informados e envia o objeto completo ao endpoint `update` (o assistente não precisa reenviar tudo).

## Ferramentas (FR-017)

| Ferramenta | Tipo | Chamada na API |
|---|---|---|
| `account_get_profile` | leitura | `GET api/auth/me` |
| `dashboard_get_analytics` | leitura | GraphQL `dashboardAnalytics` |
| `campaigns_list` (filtros `search`, `status`, `skip`, `take`) | leitura | GraphQL `campaigns` |
| `campaign_get` (`campaignId` ou `slug`) | leitura | GraphQL `campaignById` / `campaignBySlug` (com tarefas, campos, prêmios) |
| `campaign_get_analytics` | leitura | GraphQL `campaignAnalytics` |
| `campaign_create` | escrita | `POST api/Campaign/insert` |
| `campaign_update` (patch) | escrita | `POST api/Campaign/update` |
| `campaign_set_published` (`published`) | escrita | `POST api/Campaign/update` (`isPublished`; publicar exige ≥ 1 tarefa — erro da API) |
| `campaign_duplicate` | escrita | `POST api/Campaign/duplicate/{id}` |
| `campaign_delete` | **D** | `DELETE api/Campaign/delete/{id}` |
| `entry_types_catalog` | leitura | estático no MCP: tipos habilitados (`EntryActionTypes.Enabled`), campos exigidos por tipo, únicos/diários — gerado de `Viralt.DTO` |
| `entries_list` | leitura | `GET api/CampaignEntry/list/{campaignId}` (com `stats`; código secreto incluído, como no painel) |
| `entry_create` / `entry_update` (patch) | escrita | `POST api/CampaignEntry/insert` / `update` |
| `entries_reorder` (`[{entryId, sortOrder}]`) | escrita | `POST api/CampaignEntry/reorder` |
| `entry_delete` | **D** | `DELETE api/CampaignEntry/delete/{id}` |
| `field_create` / `field_update` (patch) | escrita | `POST api/CampaignField/insert` / `update` |
| `field_delete` | **D** | `DELETE api/CampaignField/delete/{id}` |
| `prizes_list` | leitura | GraphQL `prizesByCampaign` |
| `prize_create` / `prize_update` (patch) | escrita | `POST api/Prize/insert` / `update` |
| `prize_delete` | **D** | `DELETE api/Prize/delete/{id}` |
| `image_upload_campaign` (`fileName`, `contentBase64`) | escrita | `POST api/Image/campaign` (multipart) → `{ key, url }` |
| `participants_list` (filtros, ordenação por pontos) | leitura | GraphQL `clientsByCampaign` |
| `participant_get` | leitura | GraphQL `clientById` |
| `participants_leaderboard` (`take` ≤ 100) | leitura | GraphQL `clientsByCampaign` ordenado por pontos |
| `participants_export` (`format` csv) | leitura | `GET api/Client/export/{campaignId}` → texto CSV |
| `participant_disqualify` | **D** | `POST api/Client/disqualify/{id}` |
| `participant_delete` | **D** | `DELETE api/Client/delete/{id}` |
| `answers_list` | leitura | `GET api/Client/answers/{campaignId}` |
| `newsletter_export` | leitura | `GET api/Client/newsletter/{campaignId}` → texto CSV |
| `entry_submissions_list` (`status` 1/2/3) | leitura | `GET api/Client/submissions/{campaignId}` |
| `entry_submission_get_file` | leitura | `GET api/Client/submission-file/{id}` → recurso embutido (imagem/PDF) |
| `entry_submission_approve` | escrita | `POST api/Client/submissions/{id}/approve` |
| `entry_submission_reject` (`reason`) | **D** | `POST api/Client/submissions/{id}/reject` |
| `gallery_submissions_list` | leitura | `GET api/Submission/listbycampaign/{campaignId}` |
| `gallery_submission_moderate` (`status`) | escrita | `POST api/Submission/moderate` |
| `winners_list` | leitura | GraphQL `winnersByCampaign` |
| `winners_draw` (`winnerCount`, `selectionMethod`) | **D** | `POST api/Campaign/draw/{id}` |
| `winner_notify` | **D** (envia e-mail) | `POST api/Winner/notify/{winnerId}` |
| `winners_notify_all` | **D** (envia e-mail) | `POST api/Winner/notifyall/{campaignId}` |

Fora do MCP (FR-018): `api/auth/*` exceto `GET me`, `api/AccessToken/*`, `api/Public/*`,
`api/External/*`, `api/dev/*`, `api/Original/*`, `api/Image/uploadImageUser`, consultas GraphQL públicas.

## Regra de manutenção (FR-026)

Todo endpoint novo do organizador na API entra nesta tabela e ganha ferramenta na mesma entrega; um
teste do `Viralt.Mcp.Tests` compara a lista de rotas `[Authorize]` da API (por reflexão sobre os
controllers) com o mapa de ferramentas + a lista de exclusões, e falha se aparecer rota sem destino.
