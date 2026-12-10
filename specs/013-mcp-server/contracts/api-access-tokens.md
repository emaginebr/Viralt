# Contract: API de tokens de acesso e autenticação por token

Todas as rotas abaixo exigem sessão do painel (JWT, política `InteractiveSession`); chamadas com token
pessoal recebem **403** `code: INTERACTIVE_SESSION_REQUIRED`.

## `GET api/AccessToken/settings`

```json
{ "sucesso": true, "mcpUrl": "https://viralt.emagine.com.br/mcp", "tokenPrefix": "vrt_pat_",
  "maxActive": 10, "maxDays": 366 }
```

`mcpUrl` vem de `Mcp:PublicUrl` (appsettings/configmap; local `http://localhost:5100/mcp`).

## `GET api/AccessToken/list`

Tokens do usuário logado, mais recentes primeiro (sem `value`, sem hash).

```json
{ "sucesso": true, "activeCount": 2, "maxActive": 10,
  "tokens": [ { "patId": 7, "name": "Claude no notebook", "tokenPrefix": "vrt_pat_Ab3x",
                "createdAt": "2026-12-09T13:00:00", "expiresAt": "2027-03-09T02:59:59",
                "lastUsedAt": null, "revokedAt": null, "status": "active" } ] }
```

## `POST api/AccessToken/insert`

Corpo `{ "name": "Claude no notebook", "expiresAt": "2027-03-09T02:59:59Z" }`.

- 200: `{ "sucesso": true, "token": { …AccessTokenInfo }, "value": "vrt_pat_…(51)" }` — única vez em
  que `value` existe.
- 400 `code`: `NAME_REQUIRED`, `NAME_TOO_LONG`, `EXPIRES_AT_INVALID`, `TOO_MANY_TOKENS`.

## `POST api/AccessToken/revoke/{patId}`

- 200 `{ "sucesso": true }`; revogar de novo é idempotente (200).
- 404 se o token não for do usuário.

## Autenticação por token (todas as rotas `[Authorize]` e `/graphql`)

- `Authorization: Bearer vrt_pat_…` → esquema `PersonalAccessToken`.
- Inválido, expirado, revogado ou usuário inexistente → **401** com
  `WWW-Authenticate: Bearer error="invalid_token"` e corpo
  `{ "sucesso": false, "code": "TOKEN_INVALID", "mensagem": "Token inválido, expirado ou revogado. Crie um novo em Conta > Tokens de acesso." }`
  (mesma resposta para todos os casos).
- Rotas que recusam token (403 `INTERACTIVE_SESSION_REQUIRED`): `PUT api/auth/me`,
  `POST api/auth/change-password`, `POST api/auth/resend-confirmation`, `api/AccessToken/*`.
  `GET api/auth/me` aceita token.
- O valor do token nunca é registrado em log (o handler loga só `pat_id`).

## E-mail `access-token-expiring`

Modelo novo em `EmailTemplates/{pt,en,es}/access-token-expiring.{html,txt}`: assunto "Seu token de
acesso do Viralt expira em {{days}} dias"; campos `name`, `tokenName`, `tokenPrefix`, `expiresAt`
(data no idioma), `manageUrl` = `{Frontend:BaseUrl}/account/access-tokens`. Listado no
`GET api/dev/email-preview`.
