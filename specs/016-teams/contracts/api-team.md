# Contrato: API de times e convites

Respostas com `sucesso`/`mensagem`/`erros`; erros de regra com `code`. Todas `[Authorize]` e exigem
e-mail confirmado, salvo indicação.

## Dono (`api/Team`)

| Método | Rota | Corpo | Resposta / erros |
|---|---|---|---|
| GET | `api/Team` | — | `{ members: [{ userId, name, email, joinedAt, writeBrandIds: [] }], invites: [{ inviteId, kind: "email"\|"link", email, tokenPrefix, status, expiresAt, maxUses, useCount, createdAt }], brands: [{ brandId, name, logoImageUrl }], maxMembers, count (= número de membros) }` |
| POST | `api/Team/invite-email` | `{ email }` | 200 `{ invite }`; `INVALID_EMAIL`, `CANNOT_INVITE_SELF`, `ALREADY_MEMBER`, `TEAM_FULL`, `TEAM_INVITE_LIMIT` (429-like 400); reenviar para e-mail com convite pendente revoga o anterior e cria outro. `[EmailRateLimit]` |
| POST | `api/Team/invite-link` | `{ expiresInDays: 1–30 (padrão 7), maxUses: 1–100 \| null }` | 200 `{ invite, url }` — `url` (com o token) só nesta resposta; `TEAM_FULL` |
| DELETE | `api/Team/invite/{inviteId}` | — | 200; 404 `INVITE_NOT_FOUND` |
| DELETE | `api/Team/member/{memberUserId}` | — | 200 (remove membro + permissões); 404 `MEMBER_NOT_FOUND` |
| PUT | `api/Team/member/{memberUserId}/permissions` | `{ writeBrandIds: [long] }` | 200 `{ member }` (substitui a lista); 404 `MEMBER_NOT_FOUND`; `BRAND_NOT_FOUND` se alguma marca não for do dono |

## Membro

| Método | Rota | Resposta |
|---|---|---|
| GET | `api/Team/memberships` | `{ teams: [{ ownerUserId, ownerName, joinedAt, writeBrandIds: [] }] }` |
| POST | `api/Team/leave/{ownerUserId}` | 200; 404 `MEMBER_NOT_FOUND` |

## Convite (`api/TeamInvite`)

| Método | Rota | Auth | Resposta |
|---|---|---|---|
| GET | `api/TeamInvite/{token}` | anônimo (rate limit `auth`) | `{ ownerName, kind: "email"\|"link", emailHint (a***@exemplo.com, kind 1), status: "pending"\|"expired"\|"revoked"\|"accepted" }`; token inválido → 404 `INVITE_INVALID` |
| POST | `api/TeamInvite/accept` | JWT interativo (`InteractiveSession`) + e-mail confirmado | `{ token }` → 200 `{ ownerUserId, ownerName }`; `INVITE_INVALID` (inexistente/expirado/revogado/esgotado), `INVITE_EMAIL_MISMATCH`, `ALREADY_MEMBER`, `CANNOT_JOIN_OWN_TEAM`, `TEAM_FULL` |
| GET | `api/TeamInvite/pending` | JWT ou PAT + e-mail confirmado | 200 `{ invites: [{ inviteId, ownerUserId, ownerName, expiresAt, createdAt }] }` — convites `kind = email` pendentes e não expirados para o e-mail atual do usuário (normalizado, sem diferenciar maiúsculas), excluindo times de que já é membro e o próprio time; fora do MCP (lado do convidado) |
| POST | `api/TeamInvite/accept-pending/{inviteId}` | JWT interativo (`InteractiveSession`) + e-mail confirmado | 200 `{ ownerUserId, ownerName }`, mesmas regras do `accept`; inexistente, convite por link ou para outro e-mail → 404 `INVITE_INVALID` (não revela convites alheios); expirado/revogado → `INVITE_INVALID`; `ALREADY_MEMBER`, `CANNOT_JOIN_OWN_TEAM`, `TEAM_FULL`; fora do MCP |

## Mudanças nos contratos existentes

- **Acesso**: sem acesso → 404 (como hoje). Com leitura e sem gravação, em escrita ou dados pessoais
  → **403** `{ code: "ACCESS_WRITE_REQUIRED" }`. Ação exclusiva do dono → 403 `ACCESS_OWNER_REQUIRED`.
  Matriz completa em `access-matrix.md`.
- **E-mail não confirmado**: qualquer ação autenticada (REST, GraphQL admin, MCP) → 403
  `{ code: "EMAIL_NOT_CONFIRMED" }`, exceto `GET/PUT api/auth/me`, `resend-confirmation`,
  `confirm-email`, `change-password`.
- **Marca** (`api/Brand/list|get`): incluem marcas dos times de que o usuário é membro, com
  `owner { userId, name }` e `access { role, canWrite, canViewPersonalData }`; `count`/`max` seguem
  só as marcas próprias.
- **Campanha** (`api/Campaign/get`, GraphQL admin `campaigns`/`campaignById`): `owner`, `access`,
  `createdByUserId`. GraphQL `campaigns` lista campanhas de todas as marcas legíveis; aceita
  `where: { userId: { eq } }` para filtrar por time.
- **Imagem** (`POST api/image/campaign`): campo de formulário opcional `brandId`; com ele, exige
  gravação na marca e grava em `campaigns/{donoDaMarca}/`.
- **Insert de campanha**: `brandId` pode ser de marca do time com gravação; a campanha nasce com
  `user_id` = dono da marca e `created_by_user_id` = usuário.
- **Insert de marca**: só na própria conta (membros não criam marcas para o time).
