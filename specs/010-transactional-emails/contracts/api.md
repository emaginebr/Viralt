# Contrato da API: feature 010

## 1. Conta do organizador (`api/auth`)

| Método | Rota | Auth | Rate limit | Corpo / resposta |
|---|---|---|---|---|
| POST | `register` | anônimo | `auth` | igual; após gravar, envia `account-welcome` com o link. Resposta ganha `user.emailConfirmed: false` |
| POST | `login` | anônimo | `auth` | `user.emailConfirmed` |
| GET | `me` | Bearer | — | `emailConfirmed` |
| PUT | `me` | Bearer | — | e-mail diferente → `emailConfirmed: false` e envio de `account-confirm-email` |
| POST | `confirm-email` | anônimo | `auth` | `{ code }` → `{ sucesso: true }` ou `400 { sucesso: false, code: INVALID_CONFIRMATION_LINK \| CONFIRMATION_LINK_EXPIRED \| CONFIRMATION_LINK_USED, mensagem }` |
| POST | `resend-confirmation` | Bearer | `email` | `{ sucesso: true }`; já confirmado → `{ sucesso: false, code: EMAIL_ALREADY_CONFIRMED }`; limite do usuário (1/min, 5/h) → `429 { code: CONFIRMATION_RATE_LIMITED, retryAfterSeconds }` |
| POST | `forgot-password` | anônimo | `auth` + `email` | igual; e-mail pelo modelo `password-reset` |
| POST | `change-password`, `reset-password` | — | — | igual; após sucesso, envia `password-changed` |

## 2. Participante (`api/Public`)

| Método | Rota | Rate limit | Contrato |
|---|---|---|---|
| POST | `register` | (existente) | aceita `language` (`pt`/`en`/`es`). Com `requireEmailVerification`: envia a confirmação (dentro de `participant-welcome` se as boas-vindas estiverem ligadas) e **não** credita a indicação ainda. Sem verificação: boas-vindas se ligadas. Marca `email_invites.registered_client_id` se houver convite para o e-mail |
| POST | `send-confirmation` | `email` | `{ token }` → `{ sucesso: true }` / `{ sucesso: false, code: EMAIL_REQUIRED \| EMAIL_ALREADY_CONFIRMED \| CONFIRMATION_RATE_LIMITED (+ retryAfterSeconds) \| client_not_found }` |
| POST | `confirm-email` | `auth` | `{ code }` → `{ sucesso: true, campaignSlug, entriesEarned, totalEntries }` (pontos do tipo 50 creditados nesta chamada, 0 se não houver) / `{ sucesso: false, code: INVALID_CONFIRMATION_LINK \| CONFIRMATION_LINK_EXPIRED \| CONFIRMATION_LINK_USED }`; link vencido ou usado devolve também `campaignSlug` para a página oferecer novo link |
| POST | `invite-friends` | `email` | ver §3 |
| POST | `complete-entry` | `entry` | novas regras abaixo |
| POST | `submit-entry` | `entry-upload` | regra de verificação abaixo |

### Regras novas no cumprimento (`EntryCompletionService`)

Depois de "campanha aberta" (regra 4):

- **4b. E-mail confirmado**: se `campaign.requireEmailVerification` e o participante não confirmou,
  recusa com `EMAIL_NOT_CONFIRMED` — exceto no tipo 50, que segue a regra dele.

Resposta por tipo (passo 9):

| Tipo | Regra |
|---|---|
| 50 | participante sem e-mail → `EMAIL_REQUIRED`; confirmado → credita (uma vez); não confirmado → `EMAIL_NOT_CONFIRMED` |
| 51 | sempre `USE_INVITE_FORM` |

## 3. `POST api/Public/invite-friends`

```json
{ "token": "…", "entryId": 80, "emails": ["ana@x.com", "bia@y.com"] }
```

Ordem: corpo válido; regras 1–8 do cumprimento (inclusive 4b) para a tarefa 51; `emails` com 1 a 5
itens (senão `400`); por e-mail, nesta ordem: formato (`INVALID_EMAIL`), próprio (`SELF`), repetido na
lista (`DUPLICATE`), já convidado na campanha (`ALREADY_INVITED`), já inscrito (`ALREADY_REGISTERED`),
limite (`LIMIT_REACHED`: 20 convites do participante na campanha ou `referralLimit` convites
pontuados). Aceito → grava convite + linha em `client_entries` + envia `friend-invite`; falha no envio
desfaz os dois (`SEND_FAILED`).

```json
{ "sucesso": true, "entriesEarned": 6, "totalEntries": 14,
  "results": [ { "email": "ana@x.com", "status": "sent" }, { "email": "bia@y.com", "status": "ALREADY_INVITED" } ] }
```

Nenhum enviado → `{ sucesso: false, code: "NO_INVITE_SENT", results: [...] }`.

## 4. Validador (`CampaignEntryValidator`) e serviço

| Tipo | Regra | Mensagem |
|---|---|---|
| 50, 51 | `daily` falso | `daily: esta ação não pode ser diária` |
| 51 | `mandatory` falso | `mandatory: a ação de convite não pode ser obrigatória` |
| 51 | `referralLimit` nulo ou 1–20 | `referralLimit: o limite de convites deve estar entre 1 e 20` |
| 50 / 51 | uma por campanha (`CampaignEntryService`) | `entryType: a campanha já tem uma tarefa de confirmação de e-mail` / `…de convite por e-mail` |

## 5. GraphQL público

```graphql
myParticipant(token: String!): { emailVerified: Boolean! }
myInvites(token: String!): [{ maskedEmail: String!, createdAt: DateTime!, registered: Boolean! }]
```

O e-mail completo do convidado nunca sai. `CampaignEntryType` não muda (o tipo 51 usa `referralLimit`).

## 6. Startup

- Policy `email`: 10 por minuto por IP, janela fixa.
- DI: `IEmailTemplateService` (singleton), `IEmailNotificationService`, `IEmailConfirmationService`,
  `IEmailInviteService`; endpoint `api/dev/email-preview/{templateId}` só em Development.
- `Frontend__BaseUrl` passa a ser usado também nos links de confirmação e convite (sem ele, o envio
  falha e é registrado; a ação principal segue).

## 7. Erros de envio

`MailerSendException` (401/403/422/429/timeout) capturada no `EmailNotificationService`: log com o id
do modelo e o id do destinatário (usuário/participante), nunca o link, o código, o token nem o corpo.
