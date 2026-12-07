# Data Model: feature 010

Uma migration: **`AddTransactionalEmails`**.

## Tabela nova `email_confirmation_tokens`

| Coluna | Tipo | Regra |
|---|---|---|
| `token_id` | `bigint` identity, PK `email_confirmation_tokens_pkey` | |
| `purpose` | `integer` | 1 conta do organizador, 2 participante |
| `user_id` | `bigint NULL`, FK `fk_user_email_confirmation_token` (`ClientSetNull`) | preenchido quando `purpose = 1` |
| `client_id` | `bigint NULL`, FK `fk_client_email_confirmation_token` (`ClientSetNull`) | preenchido quando `purpose = 2` |
| `email` | `varchar(180)` | e-mail normalizado no momento do pedido |
| `token_hash` | `varchar(64)` único | SHA-256 hex do código do link |
| `created_at` | `timestamp without time zone` | UTC |
| `expires_at` | `timestamp without time zone` | `created_at` + 24 h |
| `used_at` | `timestamp without time zone NULL` | uso único; invalidação de anteriores também preenche |

Índices: `token_hash` (único), `(user_id)`, `(client_id)`.

## Tabela nova `email_invites`

| Coluna | Tipo | Regra |
|---|---|---|
| `invite_id` | `bigint` identity, PK | |
| `campaign_id` | `bigint`, FK `fk_campaign_email_invite` (`ClientSetNull`) | |
| `client_id` | `bigint`, FK `fk_client_email_invite` (`ClientSetNull`) | quem convidou |
| `entry_id` | `bigint NULL`, FK `fk_campaign_entry_email_invite` (`ClientSetNull`) | tarefa tipo 51 |
| `email` | `varchar(180)` | normalizado (`Trim` + minúsculas) |
| `created_at` | `timestamp without time zone` | UTC |
| `registered_client_id` | `bigint NULL` | preenchido quando o e-mail se inscreve na campanha |

Índice único `ux_email_invites_campaign_email` em `(campaign_id, email)`; índice em `(client_id)`.

## Colunas novas

| Tabela | Coluna | Tipo | Uso |
|---|---|---|---|
| `users` | `email_confirmed_at` | `timestamp NULL` | nulo = não confirmado; migration preenche `= created_at` nas contas existentes |
| `clients` | `email_verified_at` | `timestamp NULL` | data da confirmação (`email_verified` já existe) |
| `clients` | `language` | `varchar(5) NULL` | `pt`, `en` ou `es`; idioma dos e-mails do participante |

`campaign_entries.referral_limit` é reaproveitada no tipo 51 como "convites que pontuam" (1–20; nulo
= 20).

## Tipos de ação (enum fixo)

| Valor | `EntryActionType` | Nome (pt) | `kind` | Regras |
|---|---|---|---|---|
| 50 | `ConfirmEmail` | Confirmar e-mail | `confirmEmail` | sem campo próprio; uma por campanha; não diária; pode ser obrigatória |
| 51 | `EmailInvite` | Convidar amigos por e-mail | `emailInvite` | `referralLimit` 1–20 opcional; uma por campanha; não diária nem obrigatória |

Conjuntos: `Enabled` = 47 + {50, 51} = **49**; `OnceOnlyTypes` += {50, 51}.

## Estados

```mermaid
stateDiagram-v2
    [*] --> Pendente: link pedido (24 h)
    Pendente --> Usado: link aberto dentro da validade
    Pendente --> Vencido: passou de 24 h
    Pendente --> Substituido: novo link pedido
    Usado --> [*]
    Vencido --> [*]
    Substituido --> [*]
```

Participante: `email_verified` false → true (nunca volta). Organizador: `email_confirmed_at` nulo →
preenchido; volta a nulo se o e-mail da conta mudar.

## DTOs

- `UserProfileInfo` / resposta de login: `emailConfirmed` (bool).
- `ConfirmEmailRequest { code }`; `ConfirmEmailResult { sucesso, mensagem, code, campaignSlug?, entriesEarned?, totalEntries? }`.
- `SendConfirmationRequest { token }`.
- `InviteFriendsRequest { token, entryId, emails[] }`; `InviteFriendsResult { sucesso, code?, results[{ email, status }], entriesEarned, totalEntries }`.
- `RegisterRequest` (público) ganha `language`.
- GraphQL público: `myParticipant(token) { emailVerified }`, `myInvites(token) { maskedEmail createdAt registered }`.
- `RenderedEmail { Subject, Html, Text }` (Infra.Interfaces).

## Modelos de e-mail

| Id | Destinatário | Idiomas | Campos |
|---|---|---|---|
| `account-welcome` | organizador | pt | `name`, `confirmLink` |
| `account-confirm-email` | organizador | pt | `name`, `confirmLink` |
| `password-reset` | organizador | pt | `name`, `resetLink` |
| `password-changed` | organizador | pt | `name`, `changedAt`, `forgotLink` |
| `participant-confirm-email` | participante | pt, en, es | `name`, `campaignTitle`, `confirmLink` |
| `participant-welcome` | participante | pt, en, es | `name`, `campaignTitle`, `subject`, `body` (texto do organizador), `referralLink`, bloco opcional `confirmLink` |
| `friend-invite` | amigo convidado | pt, en, es | `inviterName`, `campaignTitle`, `campaignLink` |
| `winner-notification` | ganhador | pt, en, es | `name`, `campaignTitle`, `prizeTitle` |

Layout comum `_layout.html`/`_layout.txt` por idioma: logo, cor da marca, rodapé ("Você recebeu este
e-mail porque…").
