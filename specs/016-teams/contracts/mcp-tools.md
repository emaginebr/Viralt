# Contrato: MCP (48 → 56 ferramentas)

| Ferramenta | Rota | Observação |
|---|---|---|
| `team_get` | `GET api/Team` | membros, permissões, convites, marcas |
| `team_memberships_list` | `GET api/Team/memberships` | times de que a conta é membro |
| `team_invite_email` | `POST api/Team/invite-email` | envia e-mail |
| `team_invite_link_create` | `POST api/Team/invite-link` | devolve a URL uma única vez |
| `team_invite_revoke` | `DELETE api/Team/invite/{inviteId}` | destrutiva |
| `team_member_remove` | `DELETE api/Team/member/{memberUserId}` | destrutiva |
| `team_member_set_permissions` | `PUT api/Team/member/{memberUserId}/permissions` | substitui a lista de marcas com gravação |
| `team_leave` | `POST api/Team/leave/{ownerUserId}` | destrutiva |

- `POST api/TeamInvite/accept` exige sessão interativa → em `Excluded` do `RouteCoverageTests`.
  `GET api/TeamInvite/{token}` é anônimo (não é rota de organizador).
- `ToolRouteMap.cs` com as 8 rotas; `RouteCoverageTests` 56.
- Descrições das ferramentas de marca/campanha mencionam que listas incluem marcas/campanhas dos
  times da conta, com `owner` e `access`; `image_upload_campaign` ganha `brandId` opcional.
- Instruções do servidor MCP: mencionar times e o erro `ACCESS_WRITE_REQUIRED`.
