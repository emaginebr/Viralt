# Contrato: API de autenticação (`api/auth`)

Base: `{VITE_API_URL}/api/auth`. O JSON é em camelCase. O `[Authorize]` fica na classe, e as rotas
anônimas são marcadas com `[AllowAnonymous]`. Todas as rotas anônimas usam a política de rate limit
`auth` (R3). Uma requisição acima do limite recebe `429`.

Em caso de erro, a resposta segue o padrão do projeto: `{ sucesso: false, mensagem, erros }`, com o
status HTTP adequado.

| Método e rota | Auth | Corpo | Resposta de sucesso |
|---|---|---|---|
| `POST /register` | anônimo | `{ name, email, password }` | `200 { token, expiresAt, user }` |
| `POST /login` | anônimo | `{ email, password }` | `200 { token, expiresAt, user }` |
| `GET /me` | Bearer | — | `200 { userId, name, email, createdAt }` |
| `PUT /me` | Bearer | `{ name, email }` | `200 user` |
| `POST /change-password` | Bearer | `{ currentPassword, newPassword }` | `204` |
| `POST /forgot-password` | anônimo | `{ email }` | `200 { mensagem }`, sempre igual |
| `POST /reset-password` | anônimo | `{ token, newPassword }` | `204` |

`user` = `{ userId, name, email }`. `expiresAt` está em UTC ISO-8601 e é igual ao `exp` do JWT.

## Regras

- **E-mail no cadastro**: já existente → `409 { mensagem: "E-mail já cadastrado" }`. No cadastro
  isso é aceito, porque a constitution só proíbe revelar a existência no login e na recuperação.
- **Falha no login**: qualquer falha (e-mail inexistente, senha errada, conta inativa ou bloqueada)
  → `401 { mensagem: "E-mail ou senha inválidos" }`.
- **Troca de e-mail no `PUT /me`**: o novo e-mail já usado por outra conta → `409`.
- **`change-password`**: com a senha atual errada → `400`.
- **`reset-password`**: com token inválido, expirado ou usado → `400 { mensagem: "Link inválido ou
  expirado" }`. No sucesso, o token é marcado como usado e o contador de falhas é zerado.
- **Token**: JWT HS256 com as claims `sub`, `email`, `name` e `jti`. O header é
  `Authorization: Bearer {token}`. O esquema `Basic` é recusado com `401`.

## Endpoints removidos

`api/User/*` (loginwithemail, getme, getbyemail, getBySlug, insert, update, haspassword,
changepassword, sendrecoverymail, changepasswordusinghash, list) e `api/Image/uploadImageUser`.

O upload de imagem do organizador, se ainda tiver uso, passa para `IImageAppService` (S3, prefixo
`viralt/`), num endpoint autenticado do `ImageController`. Se não tiver uso, é removido.

## Endpoints existentes afetados

Todas as rotas autenticadas de Campaign, CampaignEntry, CampaignField, Prize, Winner, Client e
Submission, além do GraphQL admin, passam a:
- exigir Bearer;
- obter o usuário por `User.GetUserId()`;
- responder `404` para recursos de outro dono.
