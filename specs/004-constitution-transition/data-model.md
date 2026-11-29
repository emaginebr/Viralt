# Data Model: Pendências de transição (004)

As convenções seguem a constitution (V. Banco de Dados):
- tabelas em `snake_case` plural;
- PK `bigint` identity com o nome `{entity}_id`;
- `timestamp without time zone`;
- FK com `ClientSetNull` e o nome `fk_{parent}_{child}`.

## 1. `users` (nova): organizador

| Coluna | Tipo | Regras |
|---|---|---|
| `user_id` | bigint identity | PK |
| `name` | varchar(120) | obrigatório |
| `email` | varchar(180) | obrigatório, gravado em minúsculas, com índice único `ix_users_email` |
| `password_hash` | varchar(512) | obrigatório, gerado pelo `PasswordHasher<User>`. Nunca é exposto em DTO nem em log |
| `is_active` | boolean DEFAULT true | conta bloqueada não loga |
| `failed_login_count` | integer DEFAULT 0 | zerado no login com sucesso |
| `lockout_until` | timestamp NULL | 5 falhas = agora + 15 min (R3) |
| `created_at` | timestamp | UTC |
| `updated_at` | timestamp | UTC |
| `last_login_at` | timestamp NULL | atualizado no login |

**Validação dos DTOs** (FluentValidation, quando houver no projeto, ou validação no service):
- `name`: de 2 a 120 caracteres.
- `email`: formato válido, até 180 caracteres.
- Senha: de 8 a 128 caracteres, com pelo menos uma letra e um número.

**Relações**: `User 1—N Campaign`, `User 1—N Brand` e `User 1—N Webhook`, pelas colunas `user_id`
que já existem.

## 2. `password_reset_tokens` (nova)

| Coluna | Tipo | Regras |
|---|---|---|
| `password_reset_token_id` | bigint identity | PK |
| `user_id` | bigint | FK `fk_user_password_reset_token` |
| `token_hash` | varchar(64) | SHA-256 em hex do token enviado, com índice único |
| `expires_at` | timestamp | criação + 1 h |
| `used_at` | timestamp NULL | preenchido no reset. A partir daí o token é inválido |
| `created_at` | timestamp | |

**Estados**: o token começa `ativo` e passa a `usado` (com `used_at`) ou `expirado` (quando
`expires_at` fica para trás). Um pedido novo do mesmo usuário marca os ativos como usados.

## 3. Alterações em tabelas existentes

| Tabela | Mudança |
|---|---|
| `campaigns` | FK `fk_user_campaign` (`user_id` → `users.user_id`). Antes de criá-la, a migration apaga as campanhas órfãs e seus dependentes (R5) |
| `brands` | FK `fk_user_brand`, com o mesmo tratamento |
| `webhooks` | FK `fk_user_webhook`, com o mesmo tratamento |
| `clients` | `referral_token` passa a ser NOT NULL. A migration preenche os nulos com um código aleatório e cria o índice único `ix_clients_campaign_referral` em (`campaign_id`, `referral_token`). O `token` secreto não muda |

## 4. Participante (`clients`): as duas credenciais

| Campo | Visibilidade | Uso |
|---|---|---|
| `token` | secreto: só o participante, guardado no `localStorage` | `complete-entry`, `submit`, `myEntries`, `myReferrals`, `referralCount` |
| `referral_token` | público: vai no link `?ref=` | só a atribuição de indicação no `register` da mesma campanha |

## 5. Sessão no frontend (`localStorage`)

| Chave | Conteúdo |
|---|---|
| `viralt:auth` | `{ token, expiresAt, user: { userId, name, email } }`. É removida no logout, num 401 ou quando `expiresAt` já passou |
| `login-with-metamask:auth` | legada: o frontend a remove na inicialização |
| `viralt:participant:{slug}` | token secreto do participante, que já existia desde a 003 e não muda |

## 6. Configuração (`Secao__Chave`)

| Chave | Secreto | Padrão |
|---|---|---|
| `Jwt__Secret` | sim | sem padrão. A API não sobe com menos de 32 bytes |
| `Jwt__Issuer` / `Jwt__Audience` | não | `viralt` |
| `Jwt__ExpirationDays` | não | `90` |
| `Frontend__BaseUrl` | não | base do link de reset de senha |
| `Database__MigrateOnStartup` | não | `false`. No cluster é `true` |
| `Cors__AllowedOrigins` | não | lista de origens, fora de Development |
| `NAuth__*` | — | **removidas** |
