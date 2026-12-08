# Data Model: Métodos de pontuar do Instagram

## 1. `EntryActionType`: valores novos e alterados

| Valor | Nome | Nome na interface (pt) | Frequência | Modos | Padrão |
|---|---|---|---|---|---|
| 2 | `InstagramFollow` (alterado) | Seguir perfil | uma vez | Confiança, Comprovante | Confiança |
| 52 | `InstagramVisitProfile` | Visitar perfil | uma vez ou diária | Confiança | Confiança |
| 53 | `InstagramLike` | Curtir publicação | uma vez | Confiança, Comprovante | Confiança |
| 54 | `InstagramComment` | Comentar em publicação | uma vez | Confiança, Comprovante | Confiança |
| 55 | `InstagramTagFriends` | Marcar amigos | uma vez | Confiança, Comprovante | Confiança |
| 56 | `InstagramShare` | Compartilhar publicação | uma vez ou diária | Confiança, Comprovante | Confiança |
| 57 | `InstagramPublishPost` | Publicar post | uma vez ou diária | Comprovante | Comprovante |

Conjuntos (`EntryActionTypes`):

- `InstagramTypes` = {2, 52, 53, 54, 55, 56, 57} (novo)
- `LinkTypes`: sai o 2, ficam 35 tipos
- `OnceOnlyTypes`: entram 2, 53, 54 e 55
- `Enabled`: entram 52 a 57, total de 55; só 14 e 15 continuam desativados
- `IsInstagram(int)`; `IsProofRequired(entry)` = `IsInstagram && RequireVerification`

## 2. `campaign_entries`

| Coluna | Mudança | Uso nos tipos de Instagram |
|---|---|---|
| `target_url` | sem mudança de schema | perfil normalizado (2, 52, opcional no 57) ou publicação (53–56) |
| `entry_label` | — | palavra exigida (54, opcional, até 100); hashtags (57, até 100) |
| `instructions` | — | texto livre opcional |
| `require_verification` | passa a ter uso | `false` Confiança, `true` Comprovante |
| `min_mentions` | **nova** `integer null` | 55: 1 a 5; nos outros tipos é sempre nulo |
| `daily` | dado migrado | `false` em todas as tarefas tipo 2 |

### Regras do validador (`CampaignEntryValidator`)

| Tipo | `target_url` | `entry_label` | `min_mentions` | `require_verification` | `daily` |
|---|---|---|---|---|---|
| 2 | perfil obrigatório | — | nulo | livre | proibido |
| 52 | perfil obrigatório | — | nulo | `false` | livre |
| 53 | publicação obrigatória | — | nulo | livre | proibido |
| 54 | publicação obrigatória | opcional, até 100 | nulo | livre | proibido |
| 55 | publicação obrigatória | — | 1–5 obrigatório | livre | proibido |
| 56 | publicação obrigatória | — | nulo | livre | livre |
| 57 | perfil opcional | hashtags, até 100 | nulo | `true` | livre |

- No 57 é obrigatório pelo menos um dos dois: `target_url` ou `entry_label`.
- Cada hashtag segue `#[\p{L}\p{N}_]{1,100}`, separada por espaço.
- O serviço grava `target_url` já normalizado (R4).
- A regra de "Indicar amigos" (sem diária e sem obrigatória) não se aplica aos tipos de Instagram:
  eles podem ser obrigatórios.

## 3. `clients`

| Coluna | Tipo | Regra |
|---|---|---|
| `instagram_handle` | `varchar(30) null` (**nova**) | normalizado: minúsculas, sem "@" |

Índice `ux_clients_campaign_instagram_handle` UNIQUE (`campaign_id`, `instagram_handle`) WHERE
`instagram_handle IS NOT NULL`.

- O campo fica oculto no `ClientPublicType`. Aparece no `myParticipant`, para o próprio participante,
  e na lista de moderação, para o dono da campanha.

## 4. `client_entries`: comprovante de Instagram

| Coluna | Valor |
|---|---|
| `status` | 2 ao enviar; 1 ao aprovar; 3 ao recusar |
| `entries_earned` | 0 até aprovar; `entries` da tarefa na aprovação |
| `entry_value` | `proofUrl` normalizado (https do Instagram) ou nulo |
| `file_key`, `file_content_type` | print, quando enviado (privado) |
| `rejection_reason`, `reviewed_at` | como na feature 009 |

### Estados

```text
(sem linha) ──submit──▶ PENDENTE ──approve──▶ APROVADO (pontos)
                           │
                           └──reject──▶ RECUSADO ──submit──▶ PENDENTE (nova linha)
```

- Tarefa "uma vez": com uma linha APROVADA, recusa `already_completed`.
- Tarefa diária: com uma linha APROVADA no mesmo dia local da campanha, recusa
  `already_completed_today`.
- Com uma linha PENDENTE, recusa `SUBMISSION_PENDING`.

No modo Confiança, a conclusão continua sendo uma linha APROVADA criada pelo `complete-entry`, como
nos links.

## 5. DTOs

- `CampaignEntryInfo` e `CampaignEntryDefinitionInfo`: `MinMentions` (`int?`); `Stats`
  (`EntryStatsInfo { Approved, Pending, Rejected }`), só no `list/{campaignId}` do dono.
- `EntrySubmissionInfo`: `ProofUrl`, `InstagramHandle`, `HasFile`, `Requirement`
  (`{ TargetUrl, Keyword, Hashtags, MinMentions }`).
- `SubmitEntryRequest` (form): `InstagramHandle`, `ProofUrl`.
- GraphQL público `CampaignEntryType`: expõe `minMentions` e `requireVerification`. O `entryLabel`
  já é exposto.
- `MyParticipantInfo`: `instagramHandle`.
