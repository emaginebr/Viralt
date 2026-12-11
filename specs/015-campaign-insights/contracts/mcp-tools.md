# Contrato: MCP

## Nova ferramenta `campaign_get_performance` (48ª)

- Descrição: "Gets the performance of a campaign of the account: new participants per day (in the
  campaign time zone, zero days included) and, for every entry method, approved completions, points
  and distinct participants, ordered from the best to the worst. Disqualified participants and
  pending/rejected submissions are not counted."
- Entrada: `{ "campaignId": long }` (obrigatório).
- Chamada: `GET api/Campaign/performance/{campaignId}` com o token do chamador.
- Saída: o JSON do contrato REST sem `sucesso`/`mensagem`/`erros`.
- Somente leitura (`ReadOnly = true`, não destrutiva).
- `Tools/ToolRouteMap.cs`: `["campaign_get_performance"] = "GET api/Campaign/performance/{campaignId}"`.
- `RouteCoverageTests`: contagem esperada de ferramentas 47 → 48.

## `campaigns_list` — novo parâmetro

- `brandId` (long, opcional): "Only campaigns of this brand (from brand_list)."
- Aplicado no `where` GraphQL junto com `search` e `status` (`brandId: { eq: $brandId }`).
- Saída de cada item inalterada (já traz `brandId` e `brand { brandId name }`).

## `campaign_get` / `campaign_create` / `campaign_update` / `campaign_duplicate`

- Descrições ajustadas: o logo vem sempre da marca; `logoImage` não existe mais na entrada de
  campanha (se ainda existir no schema de entrada, remover da descrição e ignorar).
