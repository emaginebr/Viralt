# Data Model: Servidor MCP e tokens de acesso

## Tabela nova `personal_access_tokens`

| Coluna | Tipo | Regras |
|---|---|---|
| `pat_id` | bigint identity, PK `personal_access_tokens_pkey` | |
| `user_id` | bigint, FK `fk_user_personal_access_token` → `users.user_id` (`ClientSetNull`) | obrigatório |
| `name` | varchar(60) | obrigatório, 1–60 após `Trim` |
| `token_prefix` | varchar(16) | 12 primeiros caracteres do valor (`vrt_pat_XXXX`) |
| `token_hash` | varchar(64) | SHA-256 hex do valor; índice **único** `ix_personal_access_tokens_token_hash` |
| `created_at` | timestamp without time zone | UTC, na criação |
| `expires_at` | timestamp without time zone | UTC; > agora + 1 dia e ≤ agora + 366 dias |
| `last_used_at` | timestamp without time zone, null | atualizado no máximo 1×/min |
| `revoked_at` | timestamp without time zone, null | preenchido na revogação; definitivo |
| `expiry_notice_sent_at` | timestamp without time zone, null | aviso de 7 dias enviado |

Índice `ix_personal_access_tokens_user_id` (`user_id`). Migration `PersonalAccessTokens` (só cria a
tabela; nada existente muda).

### Situação (derivada, não gravada)

| Situação | Condição |
|---|---|
| `revoked` | `revoked_at` não nulo |
| `expired` | `expires_at` ≤ agora |
| `expiring` | ativo e `expires_at` ≤ agora + 7 dias |
| `active` | os demais |

Transições: `active → expiring → expired` (tempo); `active|expiring → revoked` (organizador). Nada
volta. Tokens expirados e revogados continuam na lista (histórico) e não contam no limite de 10 ativos.

### Validação (`AccessTokenInsertInfo`, FluentValidation)

- `name`: obrigatório, 1–60.
- `expiresAt`: data (o frontend envia o fim do dia escolhido no fuso do navegador, em UTC); recusa
  `EXPIRES_AT_INVALID` se ≤ agora + 1 hora ou > agora + 366 dias.
- Limite: ≥ 10 ativos → `TOO_MANY_TOKENS`.

## Usuário (sem mudança de esquema)

Conta removida/bloqueada: o handler recusa o token se o usuário não existir ou estiver bloqueado
(lockout ativo não bloqueia token — lockout é só de senha).

## Principal autenticado por token

Claims: `sub` (userId), `email`, `name`, `auth_method = pat`, `pat_id`. Esquema
`PersonalAccessToken`.

## MCP (sem persistência)

| Item | Onde | Observação |
|---|---|---|
| Limite por token | memória do pod MCP | 60/min, chave = SHA-256 do token |
| Bloqueio por IP | memória do pod MCP | 10 respostas 401 / 1 min → 5 min de 429 |
| Registro de chamada | log estruturado | prefixo, ferramenta, status, duração |

## DTOs novos (`Viralt.DTO/AccessToken/`)

```text
AccessTokenInfo        { patId, name, tokenPrefix, createdAt, expiresAt, lastUsedAt, revokedAt, status }
AccessTokenInsertInfo  { name, expiresAt }
AccessTokenCreatedResult { sucesso, mensagem, erros, token: AccessTokenInfo, value }   // value só aqui
AccessTokenListResult  { sucesso, mensagem, erros, tokens: AccessTokenInfo[], activeCount, maxActive }
McpSettingsInfo        { mcpUrl, tokenPrefix: "vrt_pat_", maxActive, maxDays }
```
