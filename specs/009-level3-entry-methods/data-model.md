# Data Model: feature 009

Uma migration: **`AddLevel3EntryMethods`**.

## `campaign_entries` (colunas novas)

| Coluna | Tipo | Uso |
|---|---|---|
| `referral_limit` | `integer NULL` | Tipo 3: máximo de indicações que pontuam (1 a 1000). Nulo = sem limite |
| `min_previous_campaigns` | `integer NULL` | Tipo 47: mínimo de campanhas anteriores (1 a 10; padrão 1 no construtor) |
| `survey_data` | `jsonb NULL` | Tipo 46: definição da pesquisa |

Colunas existentes reaproveitadas:

| Tipo | Coluna | Uso |
|---|---|---|
| 4 Newsletter | `entry_label` | Texto de consentimento (obrigatório, até 300) |
| 5 Enviar arquivo | `instructions` | O que enviar (obrigatório, até 500) |
| 16 Compra manual | `instructions` | Como comprovar (opcional, até 500) |
| 16 Compra manual | `entry_label` | Rótulo do número do pedido (opcional, até 300; vazio = sem campo de pedido) |
| 46 Pesquisa | `instructions` | Introdução (opcional, até 500) |

### `survey_data` (JSON)

```json
{
  "questions": [
    { "id": "q1", "text": "Qual produto você prefere?", "kind": "single", "required": true,
      "options": [ { "id": "o1", "text": "Camiseta" }, { "id": "o2", "text": "Boné" } ] },
    { "id": "q2", "text": "Por quê?", "kind": "text", "required": false, "options": [] }
  ]
}
```

Regras (validador, tipo 46):

- 1 a 10 perguntas; `id` de 1 a 20 caracteres `[A-Za-z0-9_-]`, únicos na pesquisa;
- `text` obrigatório, até 300;
- `kind` ∈ `text`, `single`, `multiple`;
- `single`/`multiple`: 2 a 10 opções, `id` únicos na pergunta, `text` obrigatório até 100;
- `text`: sem opções.

## `client_entries` (colunas novas)

| Coluna | Tipo | Uso |
|---|---|---|
| `file_key` | `varchar(300) NULL` | Tipos 5 e 16: chave relativa no S3 (`submissions/{campaignId}/{guid}.{ext}`). Privada |
| `file_content_type` | `varchar(100) NULL` | Tipo detectado (`image/jpeg`, `application/pdf`…) |
| `rejection_reason` | `varchar(300) NULL` | Motivo da recusa (opcional) |
| `reviewed_at` | `timestamp without time zone NULL` | Data da decisão (UTC) |
| `answer_data` | `jsonb NULL` | Tipo 46: retrato das respostas |

Colunas existentes:

| Coluna | Uso novo |
|---|---|
| `status` | `1` Aprovado (padrão, todas as linhas antigas), `2` Em análise, `3` Recusado |
| `entry_value` | 16: número do pedido (até 100); 4: texto de consentimento aceito (até 300) |
| `entries_earned` | `0` enquanto em análise ou recusado; pontos atuais da tarefa na aprovação |

Índice novo: `ix_client_entries_status` em `(status)` não é necessário; a moderação filtra por
campanha via join com `campaign_entries` (índice existente em `entry_id`).

### `answer_data` (JSON)

```json
[
  { "questionId": "q1", "question": "Qual produto você prefere?", "answer": ["Camiseta"] },
  { "questionId": "q2", "question": "Por quê?", "answer": "Uso todo dia" }
]
```

## `referrals` (coluna nova)

| Coluna | Tipo | Uso |
|---|---|---|
| `entry_id` | `bigint NULL`, FK `fk_campaign_entry_referral` (`ClientSetNull`) | Tarefa tipo 3 que pontuou; nulo quando não pontuou |

`bonus_entries_awarded` passa a ser os pontos da tarefa (ou 0).

## Transições de estado (cumprimento moderado)

```mermaid
stateDiagram-v2
    [*] --> EmAnalise: participante envia (5, 16)
    EmAnalise --> Aprovado: organizador aprova (+pontos atuais)
    EmAnalise --> Recusado: organizador recusa (motivo opcional)
    Recusado --> [*]: participante pode reenviar (nova linha)
    Aprovado --> [*]
```

- Só `EmAnalise` aceita decisão. Aprovar ou recusar de novo → `409` (`SUBMISSION_ALREADY_REVIEWED`).
- A decisão vale mesmo com a campanha encerrada.
- Tarefa removida: a linha fica com `entry_id` nulo; não aparece mais na moderação e não pode ser
  aprovada.

## DTOs (Viralt.DTO)

- `CampaignEntryDefinitionInfo`: `referralLimit`, `minPreviousCampaigns`, `survey`
  (`EntrySurveyInfo { questions: EntrySurveyQuestionInfo[] }`).
- `EntryCompletionRequest` (`complete-entry`): `consent` (bool?), `surveyAnswers`
  (`EntrySurveyAnswerInput[] { questionId, text, optionIds }`).
- `EntrySubmissionInfo` (moderação): `clientEntryId`, `clientId`, `clientName`, `clientEmail`,
  `entryId`, `entryType`, `entryTitle`, `status`, `orderNumber`, `fileContentType`, `submittedAt`,
  `reviewedAt`, `rejectionReason`. Sem `fileKey`.
- `EntryAnswerInfo`: ganha `answers` (o `answer_data` da pesquisa) para o tipo 46.
- `ClientEntry` público (`myEntries`): ganha `rejectionReason`.

## Conjuntos (`EntryActionTypes`)

- `Enabled`: 41 + {3, 4, 5, 16, 46, 47} = **47**.
- `AnswerTypes`: {7, 8, 22, **46**} (respostas no modal).
- Novo `ModeratedTypes`: {5, 16}.
- Novo `OnceOnlyTypes`: {3, 4, 47} (Diária proibida pelo validador).
