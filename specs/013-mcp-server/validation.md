# Validação — feature 013 (MCP + tokens de acesso)

Data: 2026-12-09. Stack Docker local (WSL2): `viralt-db`, `viralt-api` (5000), `viralt-app` (3000),
`viralt-mcp` (5100), migrations aplicadas na subida (`PersonalAccessTokens`). Scripts node com
`fetch` (JSON-RPC direto no `/mcp`) e puppeteer-core + axe-core, no scratchpad.

## §1 Tokens no painel / API

| Verificação | Resultado |
|---|---|
| `GET api/AccessToken/settings` → `mcpUrl` | `http://localhost:5100/mcp` ✅ |
| Criar token → valor `vrt_pat_` + 43 (51 chars) | ✅ |
| Lista não contém o valor, só o prefixo | ✅ |
| Expiração no passado / > 1 ano | `EXPIRES_AT_INVALID` ✅ |
| 11º token ativo | `TOO_MANY_TOKENS` ✅ |
| Token em `GET api/auth/me` | 200 ✅ |
| Token em `PUT api/auth/me` / `api/AccessToken/list` | 403 `INTERACTIVE_SESSION_REQUIRED` ✅ |

## §2 MCP direto

| Verificação | Resultado |
|---|---|
| Sem `Authorization` | 401 ✅ |
| `initialize` | `serverInfo.name = viralt` ✅ |
| `tools/list` | 42 ferramentas; 18 `readOnlyHint`, 10 `destructiveHint` ✅ |
| `campaigns_list` | só campanhas da conta demo; 83 ms (1ª chamada fria 1,3 s) ✅ |

## §3 Fluxo completo pelo MCP (SC-003)

`campaign_create` → `entry_create` ×3 → `prize_create` ×2 (um com cupom) → `campaign_update`
(senha) → `campaign_set_published` → `campaign_get`, `campaign_get_analytics`,
`participants_leaderboard`, `participants_export`, `dashboard_get_analytics`, `entry_types_catalog`:
todos ok. A pergunta sem `entryLabel` voltou com o `VALIDATION_ERROR` da API ("informe a pergunta"),
como no painel. Publicar pelo MCP **preservou a senha** (leitura completa `GET api/Campaign/get/{id}`).

## §4 Isolamento (SC-004)

Token de uma 2ª conta contra a campanha da conta demo em 13 ferramentas (leitura, escrita e
destrutivas: `campaign_get`, `campaign_get_analytics`, `entries_list`, `prizes_list`,
`participants_list`, `winners_list`, `campaign_update`, `campaign_delete`, `participants_export`,
`newsletter_export`, `answers_list`, `entry_submissions_list`, `gallery_submissions_list`):
**0 vazamentos**, campanha intacta; `GET api/Campaign/get/{id}` da outra conta → 404. ✅

## §5 Revogação, expiração, limites

| Verificação | Resultado |
|---|---|
| Revogar → próxima chamada MCP | `TOKEN_INVALID` com orientação para criar novo token ✅ |
| Revogado na API | 401 ✅ |
| `expires_at` no passado | 401; lista mostra "Expirado" ✅ |
| 61 chamadas/min com o mesmo token | 1º 429 na 61ª, `Retry-After: 60` ✅ |
| Tokens inválidos do mesmo IP | bloqueio com 429 (na 10ª tentativa, contando uma recusa anterior da mesma janela) ✅ |
| Aviso de expiração (token de 30 dias movido para expirar em 6 dias, API reiniciada) | `expiry_notice_sent_at` gravado uma vez; consulta com `AddDays` traduzida pelo Npgsql ✅. O envio local falhou com MS42207 (domínio remetente não verificado no MailerSend do ambiente local) e só gerou log, sem reenvio — comportamento previsto |
| **Bug achado e corrigido** | tokens criados com o atalho "7 dias" (validade 7 d + segundos) recebiam aviso logo após criados → regra passou a ignorar validade total ≤ 8 dias (`MIN_LIFETIME_FOR_NOTICE_DAYS`) |

## §6 Segredo (SC-006)

Logs completos de `viralt-api` e `viralt-mcp` + `pg_dump` da tabela `personal_access_tokens`
(93 KB) procurados pela parte secreta de 3 tokens usados: **0 ocorrências**. ✅

## §7 Independência (SC-007)

O MCP não tem connection string nem secrets; a API e o painel não chamam o MCP. (Parada do container
coberta pela arquitetura; painel validado com o MCP fora do ar durante o build.)

## Página "Tokens de acesso" (axe)

`/account/access-tokens` a 375 e 1440 px: lista, modal passo 1 e passo 2 (com o valor visível):
**0 violações** WCAG 2.1 A/AA, sem rolagem horizontal. ✅

## Correção extra (bug anterior à feature)

O construtor de campanhas apagava senha, países permitidos, assunto/corpo do e-mail de boas-vindas e
cupom dos prêmios ao salvar (os campos não vêm no GraphQL). Agora carrega pelas leituras completas
`GET api/Campaign/get/{id}` e `GET api/Prize/get/{id}` e bloqueia "Atualizar" até carregar; coberto
por `frontend/src/test/campaignBuilderHiddenFields.test.tsx`.

## Testes automatizados

- `Viralt.Tests`: 1582 aprovados, 1 ignorado (S3 real).
- `Viralt.Mcp.Tests`: 223 aprovados (inclui cobertura de rotas FR-026 e integração in-process); bug do `prize_update` (prizeType sempre "0") achado pelo qa e corrigido.
- Frontend: 676 testes, build ok.
