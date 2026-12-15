# Contract: encerrar campanha

## POST api/Campaign/end/{id}

Requer autenticação, com acesso **Write** à campanha pelo `IAccessService`.

| Situação | Resposta |
|---|---|
| sem acesso à campanha | `404` |
| leitor (sem escrita) | `403 ACCESS_WRITE_REQUIRED` |
| status 5 (Archived) | `409 { code: "CAMPAIGN_ARCHIVED" }` |
| outro status | `200` com o `CampaignInfo` atualizado (`status: 3`); idempotente se já estava 3 |

O endpoint não muda `endTime`, `isPublished` nem os ganhadores.

## MCP: `campaign_end`

- Parâmetro: `campaignId` (obrigatório).
- Chama `POST api/Campaign/end/{id}`.
- Descrição: "Ends the campaign (status Ended): the public page stops accepting participants and shows the
  winners. Cannot be undone from the panel; ask the user to confirm."
- Marcada como destrutiva (`Destructive = true`).
- Entra em `ToolRouteMap.Tools` e em `ApiRoutes.CAMPAIGN_END`. São 61 ferramentas.

## Painel

Na página da campanha (`/campaigns/:id`), quem tem escrita vê o botão secundário **"Encerrar campanha"**.

- O botão só aparece quando o status não é 3 nem 5.
- Ao clicar, abre uma confirmação **na própria página**: um bloco inline com "Encerrar" e "Voltar".
- Depois de encerrar, o badge muda para "Encerrada" e um toast confirma a ação.
- Em caso de erro, aparece um `Alert` com a mensagem da API.
- Textos em pt, en e es.
