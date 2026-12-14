# Contrato: `GET api/Dashboard/overview`

**Auth**: JWT ou PAT (`[Authorize]`). Exige e-mail confirmado (filtro global). A rota é só de leitura, sem `InteractiveSession`.

## Query

| Param | Obrigatório | Valores | Padrão |
|---|---|---|---|
| `days` | não | 7, 30, 90 | 30 |
| `tz` | não | fuso IANA (ex.: `America/Sao_Paulo`) | um fuso inválido ou ausente usa o padrão de `CampaignTimeZone` |

## 200

```json
{
  "sucesso": true, "mensagem": null, "erros": null,
  "days": 30, "timezone": "America/Sao_Paulo", "from": "2026-11-14", "to": "2026-12-13",
  "totals": { "campaigns": 4, "activeCampaigns": 2, "participants": 1520, "points": 8400, "referrals": 310, "views": 12030 },
  "periodParticipants": 420,
  "daily": [ { "date": "2026-11-14", "registrations": 12 } ],
  "entryTypes": [ { "entryType": 52, "completions": 300, "points": 900, "participants": 280, "campaigns": 2 } ],
  "topCampaigns": [ { "campaignId": 10, "title": "Sorteio de Natal", "slug": "natal", "status": 2, "periodParticipants": 300, "totalParticipants": 900 } ]
}
```

- Uma conta sem campanhas recebe os totais zerados, `daily` com zeros em cada dia, `entryTypes` vazio e `topCampaigns` vazio.
- A resposta inclui as campanhas de todos os owners legíveis (`IAccessService.ReadableOwnerIds`): as próprias e as dos times. Nenhum dado pessoal de participante.

## Erros

| HTTP | code | Quando |
|---|---|---|
| 400 | `INVALID_PERIOD` | `days` fora de 7/30/90 |
| 401 | | sem sessão |
| 403 | `EMAIL_NOT_CONFIRMED` | e-mail não confirmado |
| 403 | `PLAN_LIMIT_REACHED` (`limit: mcp`) | chamada por PAT num plano sem MCP (regra existente) |
