# Contratos de API: Métodos de pontuar do Instagram

Todas as respostas seguem o padrão do projeto: `sucesso`, `mensagem`, `erros` e, nas recusas de
cumprimento, `code`.

## 1. Painel: criar e editar tarefa (`POST api/CampaignEntry/insert` | `update`)

Campos relevantes no corpo:

```json
{
  "campaignId": 10,
  "entryType": 55,
  "title": "Marque 2 amigos",
  "entries": 3,
  "daily": false,
  "mandatory": false,
  "targetUrl": "https://www.instagram.com/p/C1a2B3c4D5e/?igsh=xyz",
  "entryLabel": null,
  "minMentions": 2,
  "requireVerification": true
}
```

- A resposta devolve o `targetUrl` normalizado (`https://www.instagram.com/p/C1a2B3c4D5e/`).
- Recusas (400, `erros` com o campo):

| Situação | Mensagem (pt) |
|---|---|
| `daily: true` em 2, 53, 54 ou 55 | "Esta ação só pode ser feita uma vez" |
| perfil inválido (2, 52, 57) | "Informe um perfil do Instagram (@usuario ou link)" |
| publicação inválida (53–56) | "Informe o link de uma publicação do Instagram" |
| `minMentions` fora de 1–5 (55) ou informado em outro tipo | "Quantidade de amigos entre 1 e 5" |
| 57 sem hashtag nem perfil | "Informe uma hashtag ou um perfil para mencionar" |
| hashtag inválida ou texto acima de 100 (57) | "Hashtags inválidas" |
| palavra exigida acima de 100 (54) | "A palavra exigida deve ter no máximo 100 caracteres" |
| `requireVerification: false` no 57 ou `true` no 52 | "Modo de verificação não disponível para esta ação" |

## 2. Painel: listar tarefas (`GET api/CampaignEntry/list/{campaignId}`)

Cada item ganha os campos abaixo (o `stats` existe em todas as tarefas):

```json
{ "entryId": 1, "entryType": 55, "minMentions": 2, "requireVerification": true,
  "stats": { "approved": 12, "pending": 3, "rejected": 1 } }
```

## 3. Público: tarefa no modo Confiança (`POST api/Public/complete-entry`)

- Funciona como hoje nas tarefas de Instagram com `requireVerification: false`.
- Numa tarefa em Comprovante (ou na 57), responde 200
  `{ "sucesso": false, "code": "PROOF_REQUIRED" }`.

## 4. Público: comprovante (`POST api/Public/submit-entry`, multipart)

| Campo | Regra |
|---|---|
| `token` | token secreto do participante |
| `entryId` | tarefa de Instagram em Comprovante |
| `instagramHandle` | obrigatório; `@ana`, `ana` ou link do perfil |
| `proofUrl` | opcional; https do Instagram |
| `file` | opcional; JPG, PNG, WEBP, GIF ou PDF, até 10 MB |

É preciso enviar pelo menos um dos dois: `proofUrl` ou `file`.

Sucesso: `{ "sucesso": true, "status": 2, "entriesEarned": 0, "totalEntries": 7, "completedAt": "…" }`.

Recusas: respondem 200 com `sucesso: false` e `code`. Os códigos da feature 009 continuam valendo.

| `code` | Quando |
|---|---|
| `PROOF_REQUIRED` | sem arquivo e sem link |
| `INVALID_PROOF_URL` | o link não é do Instagram |
| `INVALID_INSTAGRAM_HANDLE` | @ vazio ou com formato inválido |
| `INSTAGRAM_HANDLE_TAKEN` | o @ já é de outro participante da campanha |
| `INSTAGRAM_HANDLE_LOCKED` | @ diferente do gravado e o participante já tem comprovante aprovado |
| `SUBMISSION_PENDING` | já existe envio pendente nessa tarefa |
| `already_completed` / `already_completed_today` | já aprovado (uma vez / hoje) |
| `entry_type_unavailable` | a tarefa não aceita comprovante (modo Confiança ou outro tipo) |
| `INVALID_FILE_TYPE` / `FILE_TOO_LARGE` | regras de arquivo da feature 009 |
| `EMAIL_NOT_CONFIRMED`, `mandatory_pending`, `locked`, `campaign_closed` | regras gerais |

- Limites:
  - 429 acima de 5 envios por minuto por IP (policy `entry-upload`);
  - 413 acima de 11 MB;
  - 502 em caso de falha no armazenamento, com mensagem genérica.

## 5. Painel: moderação (`GET api/Client/submissions/{campaignId}?status=`)

Os itens de Instagram vêm junto dos envios das tarefas Enviar arquivo e Compra manual:

```json
{
  "clientEntryId": 91, "entryId": 5, "entryType": 55, "entryTitle": "Marque 2 amigos",
  "clientName": "Ana", "instagramHandle": "ana.souza",
  "proofUrl": "https://www.instagram.com/p/C1a2B3c4D5e/c/1798…/", "hasFile": true,
  "requirement": { "targetUrl": "https://www.instagram.com/p/C1a2B3c4D5e/", "keyword": null,
                   "hashtags": null, "minMentions": 2 },
  "status": 2, "completedAt": "…", "rejectionReason": null
}
```

- O `approve` e o `reject` funcionam sem mudança.
- `GET api/Client/submission-file/{id}`: proxy do print, só para o dono. Responde 404 quando não há
  arquivo.

## 6. GraphQL público

- `CampaignEntry`: `minMentions`, `requireVerification` e `entryLabel` (este já existia). O
  `entryValue` continua oculto.
- `myParticipant(token)`: ganha `instagramHandle`.
- `Client` (listas públicas): `instagramHandle` fica **oculto**.
