# Contrato: API de métodos de pontuar

O JSON é em camelCase, e as respostas seguem as chaves `sucesso`, `mensagem` e `erros`.

## 1. Organizador: `api/CampaignEntry` (`[Authorize]`, filtrado pelo dono)

As rotas não mudam: `POST insert`, `POST update`, `POST reorder`, `DELETE delete/{id}`. O corpo de
`insert` e `update` é o `CampaignEntryDefinitionInfo` com **um campo novo**:

```json
{
  "entryId": 0,
  "campaignId": 12,
  "entryType": 1,
  "title": "Visite nosso site",
  "entries": 3,
  "daily": false,
  "mandatory": false,
  "unlockAfterPoints": 0,
  "targetUrl": "https://exemplo.com",
  "sortOrder": 0
}
```

| Validação (FluentValidation) | Erro |
|---|---|
| `entryType` não habilitado | `400` `{ sucesso: false, erros: ["entryType: tipo de ação indisponível"] }` |
| `title` vazio ou com mais de 300 caracteres | `400` |
| `entries < 1` | `400` |
| `unlockAfterPoints < 0` | `400` |
| `mandatory && unlockAfterPoints > 0` | `400` |
| VisitPage com `targetUrl` ausente, não absoluta, sem http/https ou com mais de 500 caracteres | `400` |
| campanha de outro dono | `404` (já é assim) |

- `update` mantém o comportamento atual: tarefa inexistente ou de outro dono → `404`.
- `delete` de tarefa já cumprida apaga a tarefa, mas **mantém** os `client_entries` (o FK fica nulo,
  ClientSetNull), e o `TotalEntries` dos participantes não muda.

## 2. Publicação exige tarefa

`POST api/Campaign/insert` e `POST api/Campaign/update` com `isPublished: true`, em campanha que
**não estava publicada** e não tem nenhuma `campaign_entries`, respondem:

`400 { sucesso: false, mensagem: "A campanha precisa de ao menos um método de pontuar para ser publicada." }`

O construtor cria a campanha com `isPublished: false`, salva as tarefas e os prêmios e só então
publica com `update`.

## 3. Leitura (GraphQL)

- **Admin** `campaignById(campaignId) { campaignEntries { entryId entryType title entries daily mandatory unlockAfterPoints sortOrder targetUrl icon } }`,
  filtrado pelo dono, como hoje.
- **Público** `campaign(slug) { campaignEntries { entryId entryType title entries daily mandatory unlockAfterPoints sortOrder targetUrl icon instructions } }`.
  Os campos `externalEntryId`, `externalProvider`, `entryValue`, `clientEntries` e
  `campaignEntryOptions` **saem** do schema.
- `myEntries(token)` devolve **todas** as linhas de cumprimento do participante (`entryId`,
  `completedAt`, `entriesEarned`, `status`). Pode haver várias linhas por tarefa diária.

## 4. Participante: `POST api/Public/complete-entry` (anônimo)

Requisição: `{ "token": "<token secreto>", "entryId": 45, "entryValue": null }`, a mesma de hoje.

Sucesso, `200`:

```json
{ "sucesso": true, "entriesEarned": 3, "totalEntries": 8, "completedAt": "2026-12-01T14:03:00" }
```

Recusa, `200` com `sucesso: false`, como hoje, mais o campo **`code`**, que o frontend usa para a
mensagem localizada:

| `code` | Quando |
|---|---|
| `invalid_request` | corpo vazio |
| `client_not_found` | token inválido (inclui o uso do `referral_token`) |
| `entry_not_found` | tarefa inexistente **ou de outra campanha** |
| `campaign_closed` | campanha não publicada, antes de `startTime`, depois de `endTime` ou encerrada |
| `entry_type_unavailable` | tipo não habilitado |
| `mandatory_pending` | existe obrigatória não cumprida e a tarefa não é obrigatória |
| `locked` | `totalEntries < unlockAfterPoints` (resposta com `pointsMissing`) |
| `already_completed` | não diária já cumprida |
| `already_completed_today` | diária já cumprida no dia atual, no fuso da campanha |

As regras são avaliadas nessa ordem. Gravar o `ClientEntry` e somar `Client.TotalEntries` acontecem
num único `SaveChanges`.
