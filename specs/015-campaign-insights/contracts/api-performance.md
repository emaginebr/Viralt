# Contrato: desempenho da campanha e logo

## GET `api/Campaign/performance/{campaignId}`

`[Authorize]` (JWT ou token de acesso pessoal). Dono da campanha somente.

**200**

```json
{
  "campaignId": 12,
  "timezone": "America/Sao_Paulo",
  "from": "2027-01-11",
  "to": "2027-01-14",
  "totalParticipants": 7,
  "daily": [
    { "date": "2027-01-11", "registrations": 3 },
    { "date": "2027-01-12", "registrations": 0 },
    { "date": "2027-01-13", "registrations": 1 },
    { "date": "2027-01-14", "registrations": 3 }
  ],
  "entries": [
    { "entryId": 40, "title": "Siga no Instagram", "entryType": 2, "completions": 6, "points": 18, "participants": 6 },
    { "entryId": 41, "title": "Visite o site", "entryType": 1, "completions": 4, "points": 8, "participants": 4 },
    { "entryId": 42, "title": "Código secreto", "entryType": 8, "completions": 0, "points": 0, "participants": 0 }
  ],
  "sucesso": true,
  "mensagem": null,
  "erros": null
}
```

Campanha sem participantes: `from`/`to` `null`, `daily: []`, `totalParticipants: 0`, `entries` com
todas as tarefas zeradas.

**404** — campanha inexistente ou de outro dono (`{"sucesso":false,"mensagem":"Campanha não encontrada."}`).
**401** — sem autenticação.

Sem rate limit próprio (leitura do painel, como as demais).

## Logo da campanha (contratos existentes, comportamento alterado)

- `GET api/Campaign/get/{id}`, `POST api/Campaign/insert|update`, `POST api/Campaign/duplicate/{id}`:
  `logoImage` de entrada é ignorado; `logoImage` de saída é sempre `null`; `logoImageUrl` = logo da
  marca (`brand.logoImageUrl`) ou `null`.
- GraphQL admin e público, `Campaign.logoImageUrl`: logo da marca ou `null`. `logoImage`: `null`.

## GraphQL admin — lista com filtro de marca

A consulta da lista (`ListCampaigns`) passa a aceitar a variável opcional `$brandId: Long` aplicada
como `where: { brandId: { eq: $brandId } }` (filtragem HotChocolate já habilitada). Sem mudança de
schema se `brandId` já for filtrável em `campaigns`; caso contrário, o tipo de filtro admin de
`Campaign` passa a incluir `brandId`.
