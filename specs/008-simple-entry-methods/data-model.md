# Data model: feature 008

## 1. `EntryActionType`: disponibilidade e nível

| Nível | Tipos | `kind` (frontend) | Disponível nesta feature |
|---|---|---|---|
| 1 Link | 1 (já), 2, 9, 10, 11, 12, 13, 17, 18, 19, 20, 21, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 48 | `link` | sim (36 com o VisitPage) |
| 2 Resposta | 6 personalizada, 7 pergunta, 8 código, 22 carteira, 49 agenda | `custom`, `question`, `secretCode`, `wallet`, `calendar` | sim |
| 3 Fluxo próprio | 3, 4, 5, 16, 46, 47 | — | não ("Em breve") |
| 4 Integração | 14, 15 | — | não |

No backend, `EntryActionTypes`:

- `LinkTypes`: os 36 tipos de link;
- `AnswerTypes`: 7, 8 e 22, que guardam resposta;
- `Enabled = LinkTypes ∪ {6, 7, 8, 22, 49}`, com 41 tipos (40 novos e o VisitPage).

## 2. `campaign_entries` (alterada)

| Coluna | Tipo | Mudança | Uso |
|---|---|---|---|
| `target_url` | varchar(500) | semântica | link (nível 1, obrigatório); link opcional (6) |
| `entry_label` | varchar(300) | semântica | pergunta (7), rede (22) e título do evento (49) |
| `entry_value` | varchar(300) | semântica | **código secreto (8), privado**: nunca sai pelo GraphQL nem pelo canal público |
| `instructions` | varchar(500) | semântica | instrução (6) e dica do código (8) |
| `event_start_at` | timestamp null | **nova** | início do evento (49) |
| `event_end_at` | timestamp null | **nova** | fim do evento (49) |

Migration: `AddEntryEventDates`.

## 3. Validação por tipo (`CampaignEntryValidator`)

| Tipo | Regra |
|---|---|
| link (36) | `targetUrl` obrigatória, absoluta, `http(s)`, até 500 |
| 6 | `instructions` obrigatória (1–500); `targetUrl` opcional e válida se informada |
| 7 | `entryLabel` obrigatória (1–300) |
| 8 | `entryValue` obrigatório (1–100, sem espaço nas pontas); `instructions` opcional (até 500) |
| 22 | `entryLabel` opcional (até 60) |
| 49 | `entryLabel` opcional (até 300). `eventEndAt` ≥ `eventStartAt` quando os dois existem. Sem `eventEndAt`, a campanha precisa ter `endTime` |

## 4. `client_entries.entry_value` (a resposta)

| Tipo | Valor gravado | Validação no cumprimento | Recusa |
|---|---|---|---|
| 7 | resposta, aparada | 1–300 | `INVALID_ANSWER` |
| 8 | código acertado, aparado | igual ao código, ignorando caixa | `WRONG_CODE` / `TOO_MANY_ATTEMPTS` |
| 22 | endereço, aparado | 26–128, `[A-Za-z0-9:_-]` | `INVALID_WALLET` |
| demais | `null` | — | — |

## 5. Respostas para o organizador

```text
AnswerInfo { clientId, entryId, entryType, entryTitle, value, completedAt }
```

Vem de `client_entries` com o join nas tarefas da campanha do dono, filtrado por
`entryType ∈ AnswerTypes` e `value` preenchido.
