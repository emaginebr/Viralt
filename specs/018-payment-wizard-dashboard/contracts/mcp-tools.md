# Contrato MCP: feature 018

| Ferramenta | Rota | Parâmetros | Observação |
|---|---|---|---|
| `dashboard_get_overview` | `GET api/Dashboard/overview` | `days` (7/30/90, opcional), `timezone` (IANA, opcional) | somente leitura; `ReadOnly = true` |

- `ToolRouteMap`: `["dashboard_get_overview"] = new[] { ToolRoute.Get(Api.ApiRoutes.DASHBOARD_OVERVIEW) }` (nova constante em `Api/ApiRoutes`, como `AUTH_ME`).
- O total de ferramentas passa de 59 para 60. Atualizar a contagem em `Viralt.Mcp.Tests`, `docs/MCP.pt-BR.md` e `CLAUDE.md`.
- `dashboard_get_analytics` (GraphQL) continua como está.
