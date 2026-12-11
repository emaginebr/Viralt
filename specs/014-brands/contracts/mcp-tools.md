# Contract: ferramentas MCP (delta da feature 013)

Total: 42 → **47** (`ContractTools`, `Tools/ToolRouteMap.cs`, `RouteCoverageTests`,
`specs/013-mcp-server/contracts/mcp-tools.md` passa a apontar para este delta).

| Tool | Rota | Anotações | Entrada |
|---|---|---|---|
| `brand_list` | `GET api/Brand/list` | ReadOnly | — (resposta inclui `count`, `max` e o catálogo de redes resumido na descrição) |
| `brand_get` | `GET api/Brand/get/{id}` | ReadOnly | `brandId` |
| `brand_create` | `POST api/Brand/insert` | — | `name`, `logoImage?`, `websiteUrl?`, `contactEmail?`, `showContactEmail?`, `profiles?[]` |
| `brand_update` | `POST api/Brand/update` | Idempotent | `brandId` + campos (patch: o MCP lê a marca e mescla; `profiles` enviado substitui a lista) |
| `brand_delete` | `DELETE api/Brand/delete/{id}` | Destructive | `brandId` |

`ToolRouteMap.Excluded`: `GET api/Brand/networks` — catálogo estático, descrito nas tools de marca e
de tarefa.

Alterações:

- `campaign_create`: `brandId` obrigatório (descrição: "use brand_list"; erros `BRAND_REQUIRED`,
  `BRAND_NOT_FOUND`).
- `campaign_update`: aceita `brandId` (erro `BRAND_CHANGE_NOT_ALLOWED`).
- `entry_create` / `entry_update`: aceitam `useBrandProfile`; descrição explica perfil da marca ×
  link de conteúdo e os erros `BRAND_PROFILE_MISSING` / `URL_NOT_FROM_BRAND`.
- Instruções do servidor MCP: "Toda campanha pertence a uma marca (brand_list/brand_create); a conta
  tem limite de marcas".
