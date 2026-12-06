# Contrato: API (`dotnet-developer`)

## Organizador: `api/CampaignEntry` (insert/update)

- `CampaignEntryDefinitionInfo` ganha `eventStartAt` e `eventEndAt` (ISO, opcionais). `entryLabel`,
  `entryValue` e `instructions` passam a ser usados conforme o data-model §3.
- `EntryActionTypes.IsEnabled` passa a aceitar 41 tipos. Um tipo dos níveis 3 e 4 continua com 400.
- O `CampaignEntryValidator` recebe um bloco `When` por grupo (data-model §3). As mensagens seguem o
  padrão atual, uma por campo.

## Público: GraphQL `campaign(slug).campaignEntries`

- **Campos expostos**: `entryId`, `entryType`, `title`, `entries`, `daily`, `mandatory`,
  `unlockAfterPoints`, `sortOrder`, `icon`, `targetUrl`, `entryLabel`, `instructions`,
  `eventStartAt` e `eventEndAt`.
- **Sempre fora**: `entryValue`, `externalProvider` e `externalEntryId`.

## Público: `POST api/Public/complete-entry`

Requisição (sem mudança):

```json
{ "token": "<token>", "entryId": 45, "entryValue": "VIRALT2026" }
```

A ordem das regras não muda (docs/METODOS_DE_PONTUAR §Regras). Antes de gravar, entra a validação
por tipo:

| Tipo | Regra | Recusa (`sucesso: false`, 200) |
|---|---|---|
| 8 | limite de tentativas (antes da comparação) | `code: "TOO_MANY_ATTEMPTS"`, `retryAfterSeconds` |
| 8 | `entryValue` igual ao código | `code: "WRONG_CODE"` |
| 7 | resposta de 1 a 300 caracteres | `code: "INVALID_ANSWER"` |
| 22 | formato da carteira | `code: "INVALID_WALLET"` |

- **Sucesso**: igual ao atual (pontos creditados), gravando o `entryValue` normalizado nos tipos 7,
  8 e 22.
- **Rate limit**: policy nova `entry`, com 30 requisições por minuto por IP no `complete-entry`.
  Acima disso, 429.

## Organizador: `GET api/Client/answers/{campaignId}`

- Autenticado. Campanha de outro dono dá **404**.
- **200**:

  ```json
  [{ "clientId": 7, "entryId": 45, "entryType": 7, "entryTitle": "Qual seu sabor favorito?",
     "value": "Morango", "completedAt": "2026-12-06T15:00:00" }]
  ```

## Testes (`qa-developer`)

- **Validador**: cada tipo, com caso válido e inválido.
- **`EntryCompletionService`**:
  - link credita;
  - código certo, errado e com caixa diferente;
  - 5 erros bloqueiam e o acerto zera;
  - pergunta vazia ou longa;
  - carteira inválida;
  - nível 3 recusado;
  - regras antigas (obrigatória, desbloqueio, diária) nos tipos novos.
- **GraphQL público**: o código nunca aparece.
- **`answers`**: dono vê, outro dono recebe 404, tipos sem resposta ficam fora.
