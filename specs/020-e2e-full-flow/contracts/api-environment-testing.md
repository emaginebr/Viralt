# Contract: ambiente e atalho de testes

## GET api/environment

Anônimo, sem rate limit especial e não exposto no MCP (`ToolRouteMap.Excluded`).

```json
200 { "stage": "homologation", "payments": "sandbox" }
```

- `stage`: `development` | `homologation` | `production`. Sem configuração, vale `production`.
- `payments`: `disabled` | `sandbox` | `production`.

## POST api/testing/confirm-email

Anônimo, com rate limit `[EmailRateLimit]` (policy `email`). Não exposto no MCP.

Header: `X-Viralt-Test-Key: <Testing:ApiKey>`
Body: `{ "email": "org-20261214101500-ab12@e2e.viralt.test" }`

| Situação | Resposta |
|---|---|
| `stage = production` | `404`, sem corpo (como rota inexistente) |
| `Testing:ApiKey` vazia | `404`, sem corpo |
| header ausente ou chave diferente (comparação em tempo constante) | `404`, sem corpo; log `Warning` "testing confirm-email refused" sem a chave |
| e-mail fora de `@{Testing:EmailDomain}` (comparação sem diferenciar maiúsculas) | `400 { sucesso:false, code:"TEST_EMAIL_DOMAIN" }` |
| conta de organizador inexistente | `404 { sucesso:false, code:"USER_NOT_FOUND" }` |
| conta encontrada (já confirmada ou não) | `200 { sucesso:true, emailConfirmed:true }`; grava `email_confirmed_at` se nulo e invalida o cache do `RequireConfirmedEmailFilter` |

O log da confirmação aceita registra o userId, nunca a chave nem o token.

## Supressão de e-mails

Quando `stage != production` e o destinatário termina em `@{Testing:EmailDomain}`, o envio não chama a
MailerSend. O log registra `Information` "e-mail suppressed for test domain" com o id do template e o
userId/clientId, sem o endereço completo. O chamador recebe sucesso.
