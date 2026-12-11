# Data Model: 016-teams

Convenções: snake_case, PK `bigint` identity `{entidade}_id`, `timestamp without time zone` (UTC),
FKs `ClientSetNull` nomeadas `fk_{pai}_{filho}`. Migration `Teams`.

## team_members (nova)

| Coluna | Tipo | Regra |
|---|---|---|
| `team_member_id` | bigint PK | |
| `owner_user_id` | bigint FK users | dono do time (`fk_user_team_member_owner`) |
| `member_user_id` | bigint FK users | membro (`fk_user_team_member`) |
| `created_at` | timestamp | entrada no time |
| `invite_id` | bigint FK team_invites, null | convite usado |

Índices: único `ux_team_members_owner_member (owner_user_id, member_user_id)`;
`ix_team_members_member (member_user_id)`. Regras: `owner_user_id <> member_user_id`; máximo
`Teams:MaxMembers` (20) por dono. Remover membro = apagar a linha e as permissões dele nas marcas do
dono (mesma transação).

## brand_write_permissions (nova)

| Coluna | Tipo | Regra |
|---|---|---|
| `brand_write_permission_id` | bigint PK | |
| `brand_id` | bigint FK brands | `fk_brand_write_permission` |
| `member_user_id` | bigint FK users | `fk_user_brand_write_permission` |
| `granted_at` | timestamp | |

Índice único `ux_brand_write_permissions (brand_id, member_user_id)`. Só vale se existir
`team_members (owner = brands.user_id, member = member_user_id)`. Excluir a marca apaga as linhas.

## team_invites (nova)

| Coluna | Tipo | Regra |
|---|---|---|
| `team_invite_id` | bigint PK | |
| `owner_user_id` | bigint FK users | `fk_user_team_invite` |
| `kind` | int | 1 e-mail, 2 link |
| `email` | varchar(180), null | kind 1, minúsculo |
| `token_hash` | varchar(64) | SHA-256 hex do token `vrt_inv_…`, único |
| `token_prefix` | varchar(16) | primeiros 12 caracteres (exibição) |
| `status` | int | 1 pendente, 2 aceito (kind 1), 3 revogado |
| `max_uses` | int, null | kind 2 (null = ilimitado) |
| `use_count` | int default 0 | |
| `expires_at` | timestamp | e-mail: +7 dias; link: +1..30 dias (padrão 7) |
| `created_at` | timestamp | |
| `accepted_at` / `revoked_at` | timestamp null | |

Índices: único `ux_team_invites_token_hash`; único parcial `ux_team_invites_owner_email_pending
(owner_user_id, email) WHERE kind = 1 AND status = 1`. Estado efetivo: revogado → `revoked`;
aceito → `accepted`; `expires_at < agora` ou `use_count >= max_uses` → `expired`; senão `pending`.

## campaigns (alterada)

| Coluna | Mudança |
|---|---|
| `created_by_user_id` | nova, bigint null FK users (`fk_user_campaign_created_by`) — quem criou/duplicou |
| `user_id` | sempre o dono da marca (insert usa `brands.user_id`; update nunca altera) |

## Acesso (calculado, não armazenado)

| Papel em uma marca | Condição |
|---|---|
| `owner` | `brands.user_id = usuário` |
| `writer` | membro do time do dono **e** linha em `brand_write_permissions` |
| `reader` | membro do time do dono sem permissão de gravação |
| `none` | demais (→ 404) |

`AccessInfo { role, canWrite, canViewPersonalData }` (DTO) — `canWrite = canViewPersonalData = role
∈ {owner, writer}`. `OwnerInfo { userId, name }`.

## Configuração

`Teams:MaxMembers` (20), `Teams:EmailInviteDays` (7), `Teams:MaxEmailInvitesPerDay` (30),
`Teams:LinkInviteMaxDays` (30). Sem secrets novos.
