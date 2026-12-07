# Contrato da API: feature 009

## 1. Validador (`CampaignEntryValidator`, `insert`/`update`)

| Tipo | Campo | Regra | Mensagem |
|---|---|---|---|
| 3 | `referralLimit` | nulo ou 1–1000 | `referralLimit: o limite deve estar entre 1 e 1000` |
| 3, 4, 47 | `daily` | precisa ser `false` | `daily: esta ação não pode ser diária` |
| 4 | `entryLabel` | obrigatório, até 300 | `entryLabel: informe o texto de consentimento` / `…no máximo 300 caracteres` |
| 5 | `instructions` | obrigatório, até 500 | `instructions: informe o que o participante deve enviar` |
| 16 | `instructions` | opcional, até 500 | `instructions: o texto deve ter no máximo 500 caracteres` |
| 16 | `entryLabel` | opcional, até 300 | `entryLabel: o rótulo deve ter no máximo 300 caracteres` |
| 46 | `survey` | ver `data-model.md` | `survey: inclua de 1 a 10 perguntas`, `survey.questions[i].text: informe a pergunta`, `survey.questions[i].options: inclua de 2 a 10 opções`, `survey.questions[i].id: identificador repetido`… |
| 47 | `minPreviousCampaigns` | 1–10 (nulo → 1) | `minPreviousCampaigns: o mínimo deve estar entre 1 e 10` |

`CampaignEntryService` (depende da campanha):

| Regra | Erro |
|---|---|
| Uma única tarefa tipo 3 por campanha | `entryType: a campanha já tem uma tarefa de indicação` (`DUPLICATE_REFERRAL_ENTRY`) |

Os tipos 14 e 15 continuam `entryType: tipo de ação indisponível`.

## 2. `POST api/Public/complete-entry` (JSON, rate limit `entry`)

Corpo:

```json
{ "token": "…", "entryId": 51, "entryValue": null,
  "consent": true,
  "surveyAnswers": [ { "questionId": "q1", "optionIds": ["o1"] }, { "questionId": "q2", "text": "Uso todo dia" } ] }
```

Passo 9 (resposta por tipo), depois das regras existentes 1–8:

| Tipo | Conferência | Recusa |
|---|---|---|
| 3 | sempre recusado (crédito é automático) | `REFERRAL_AUTOMATIC` |
| 4 | participante com e-mail; `consent == true` | `EMAIL_REQUIRED`, `CONSENT_REQUIRED` |
| 5, 16 | sempre recusado (use `submit-entry`) | `FILE_REQUIRED` |
| 46 | obrigatórias respondidas; `text` 1–300 (aparado); opções existem; `single` = 1 opção; `multiple` ≥ 1 se obrigatória; perguntas desconhecidas → recusa | `INVALID_SURVEY` + `erros: ["q1: …"]` |
| 47 | participante com e-mail; ≥ N campanhas anteriores do mesmo dono | `EMAIL_REQUIRED`, `LOYALTY_NOT_ELIGIBLE` |

Mudança nas regras 6 e 8 (todas as tarefas): ver `research.md` R2 (linhas em análise contam para
"obrigatória primeiro" e bloqueiam reenvio com `SUBMISSION_PENDING`; recusadas são ignoradas).

Gravação: 4 → `entry_value` = texto de consentimento atual; 46 → `answer_data`; ambos `status 1`.

## 3. `POST api/Public/submit-entry` (multipart, rate limit `entry-upload`: 5/min por IP)

Campos: `token`, `entryId`, `file` (obrigatório), `orderNumber` (opcional, até 100, só tipo 16).
`RequestSizeLimit` 11 MB.

Ordem: regras 1–8 do `complete-entry` (com R2) → tipo ∈ {5, 16} (senão `ENTRY_TYPE_UNAVAILABLE`) →
arquivo presente (`FILE_REQUIRED`) → tamanho ≤ 10 MB (`FILE_TOO_LARGE`) → `orderNumber` ≤ 100
(`INVALID_ANSWER`) → assinatura JPG/PNG/WEBP/GIF/PDF (`INVALID_FILE_TYPE`, conferida no upload) → upload
privado. O número do pedido vem antes da assinatura para que nenhum arquivo seja gravado e depois
recusado → grava
`client_entries` com `status 2`, `entries_earned 0`.

Sucesso:

```json
{ "sucesso": true, "status": 2, "entriesEarned": 0, "totalEntries": 8, "completedAt": "2026-12-06T18:00:00" }
```

Falha do S3 → `502` com mensagem genérica (como no upload de imagens).

## 4. Moderação (autenticada, filtrada pelo dono; outro dono → `404`)

| Método | Rota | Descrição |
|---|---|---|
| GET | `/api/Client/submissions/{campaignId}?status=2` | Lista `EntrySubmissionInfo[]` (filtro opcional por status), mais recentes primeiro |
| GET | `/api/Client/submission-file/{clientEntryId}` | Conteúdo do arquivo (proxy do S3), `Content-Type` gravado, `Content-Disposition: inline`, `X-Content-Type-Options: nosniff`, `Cache-Control: private, no-store` |
| POST | `/api/Client/submissions/{clientEntryId}/approve` | Em análise → aprovado; soma os pontos atuais da tarefa. Responde a `EntrySubmissionInfo` |
| POST | `/api/Client/submissions/{clientEntryId}/reject` | Corpo `{ "reason": "Foto ilegível" }` (opcional, até 300). Em análise → recusado |

Erros: já decidido → `409` (`SUBMISSION_ALREADY_REVIEWED`); tarefa removida → `409`
(`SUBMISSION_ENTRY_DELETED`); motivo longo → `400`.

## 5. Newsletter (autenticada, dono)

`GET /api/Client/newsletter/{campaignId}` → `text/csv; charset=utf-8` com BOM,
`Content-Disposition: attachment; filename="newsletter-{campaignId}.csv"`.

```csv
Nome,E-mail,Data,Consentimento
"Ana","ana@x.com","2026-12-06 18:00:00","Quero receber novidades da Loja X"
```

Escape de aspas (`""`) e prefixo `'` para valores que começam com `=`, `+`, `-` ou `@`.

## 6. Respostas (`GET api/Client/answers/{campaignId}`)

Passa a incluir o tipo 46, com `value` = resumo e `answers` = `answer_data`:

```json
{ "clientId": 7, "entryId": 60, "entryType": 46, "entryTitle": "Pesquisa rápida", "value": null,
  "answers": [ { "questionId": "q1", "question": "Qual produto você prefere?", "answer": ["Camiseta"] } ],
  "completedAt": "2026-12-06T18:00:00" }
```

## 7. Inscrição (`POST api/Public/register`)

- `Referral` sempre registrada quando o `?ref=` é válido.
- Pontos só via tarefa tipo 3 (R6). Remove o ponto fixo.
- A resposta não muda.

## 8. GraphQL

- `CampaignEntryType` (admin e público): `referralLimit`, `minPreviousCampaigns`, `surveyData`.
  Continuam ignorados: `entryValue`, `externalProvider`, `externalEntryId`.
- `myEntries(token)`: ganha `rejectionReason`. **Nunca** expõe `fileKey`, `fileContentType` nem
  `answerData`.

## 9. Startup

- Policy `entry-upload` (5/min por IP, janela fixa).
- `IImageAppService`: `UploadSubmissionAsync(Stream, string subFolder)` → `{ key, contentType }`
  (ACL privada, imagens + PDF) e `OpenReadAsync(string key)` → `(Stream, contentType)`.
