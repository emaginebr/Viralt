# Quickstart / validação: 015-campaign-insights

Ambiente local (Docker via WSL2, banco migrado, seed `demo@viralt.local` / `Demo1234!`).

## 1. Logo da marca

1. Antes da migration, anote uma campanha com `logo_image` preenchido e a marca dela.
2. Suba a API (migration `DiscardCampaignLegacyLogo` aplicada): `campaigns.logo_image` nulo em todas.
3. `GET api/Campaign/get/{id}` → `logoImage: null`, `logoImageUrl` = `brand.logoImageUrl`.
4. Página pública `/c/{slug}`, widget e prévia do construtor mostram o logo da marca; troque o logo da
   marca → as três mudam sem editar a campanha.
5. Marca sem logo → campanha sem logo, nome da marca visível; salvar marca e criar campanha funcionam.
6. `POST api/Campaign/update` com `logoImage` qualquer → ignorado (continua `null`); `duplicate` → cópia sem logo.

## 2. Desempenho

1. Campanha com fuso `America/Sao_Paulo`, início D0. Crie participantes com `created_at` (UTC):
   D0 12:00, D0 23:30 local (= D1 02:30 UTC), D2 10:00; desqualifique um terceiro em D2.
2. `GET api/Campaign/performance/{id}` → o de 23:30 local conta em D0 (D0 = 2);
   D1 = 0; D2 = 1 (o desqualificado não conta); `to` = hoje ou fim.
3. Conclua tarefas: A aprovada ×3 (um participante diário em 2 dias), B pendente (upload) ×1, C sem
   conclusão → `entries`: A primeiro (`completions` 3, `participants` 2), B e C com 0.
4. Outro usuário → 404. Token de acesso pessoal do dono → 200.
5. MCP: `tools/list` = 48; `campaign_get_performance` devolve o mesmo JSON.

## 3. Página da campanha

1. `/campaigns/{id}` em 1440 px: prévia à direita igual à do construtor; gráficos com os valores do
   passo 2; tooltips por teclado; "Ver como tabela".
2. 1100 px: prévia reduzida (0,75). 800 px: botão "Ver prévia" abre o modal.
3. Campanha sem participantes: estados vazios; campanha futura: "A campanha começa em …".
4. Clicar na prévia não registra visualização (`viewCount` inalterado).

## 4. Filtro por marca

1. Duas marcas com campanhas → filtro "Marca" na lista; escolher A mostra só A; combinar com status e
   busca; voltar de uma campanha mantém `?brand=`; limpar filtros volta a todas.
2. MCP `campaigns_list { brandId }` → só campanhas da marca.

## 5. Testes

`dotnet test Viralt.Tests`, `dotnet test Viralt.Mcp.Tests`, `npm test`, `npm run build`.
