# Quickstart / validação: 016-teams

Ambiente local (Docker via WSL2; migration `Teams` aplicada com `dotnet ef database update`).
Usuários: **Dono** (demo@viralt.local), **Ana** e **Bruno** (contas novas).

## 1. E-mail confirmado

1. Criar Ana sem confirmar → qualquer rota do painel leva a `/account/confirm-email`; `GET
   api/Brand/list` → 403 `EMAIL_NOT_CONFIRMED`; `GET api/auth/me` → 200; GraphQL admin
   `campaigns` → erro `EMAIL_NOT_CONFIRMED`; MCP com token de Ana → mesmo erro.
2. Confirmar → painel liberado.

## 2. Convites

1. Dono convida Ana por e-mail → e-mail `team-invite` (preview `api/dev/email-preview/team-invite`);
   convite pendente em `GET api/Team`.
2. Bruno tenta aceitar o convite de Ana → `INVITE_EMAIL_MISMATCH`. Ana aceita → membro.
3. Dono gera link (1 uso) → Bruno aceita; segundo uso → `INVITE_INVALID`.
4. Revogar convite pendente → aceitar dá `INVITE_INVALID`. Convidar o próprio e-mail →
   `CANNOT_INVITE_SELF`.

## 3. Leitura

1. Ana lista marcas e campanhas → vê as do Dono com selo e `access.role = reader`.
2. Ana abre campanha → dados, prévia, desempenho, participantes sem e-mail; `GET
   api/Client/export/{id}` → 403 `ACCESS_WRITE_REQUIRED`; `POST api/Campaign/update` → 403.
3. Usuário fora do time → 404 nas mesmas rotas.

## 4. Gravação por marca

1. Dono dá gravação na marca A para Ana → Ana edita campanha da marca A (o `user_id` continua o do
   Dono), cria campanha na marca A (`created_by_user_id` = Ana), envia imagem com `brandId` (chave em
   `campaigns/{dono}/`), exporta participantes, edita o logo da marca A; marca B continua só leitura.
2. Ana tenta excluir a marca A ou gerenciar o time → 403 `ACCESS_OWNER_REQUIRED`.
3. Dono retira a permissão → próxima gravação de Ana → 403. Dono remove Ana → tudo 404.

## 5. MCP

`tools/list` = 56; `team_get`, `team_member_set_permissions` funcionam com o token do Dono; token
de Ana respeita leitura/gravação.

## 6. Testes

`dotnet test Viralt.Tests`, `dotnet test Viralt.Mcp.Tests`, `npm test`, `npm run build`.
