# Contrato: indicação de participante

## Link

```
{origem-do-frontend}/c/{slug}?ref={referralToken}
```

O `referralToken` é o código público do participante. Ele chega no campo `referralLink` da resposta
de `register`. Em nenhum caso o link contém o `token` secreto.

## `POST api/Public/register`

O corpo continua o mesmo da 003: `{ campaignSlug, name, email, phone, birthday, referralToken,
customFields }`.

- O backend resolve o `referralToken` buscando `clients.referral_token` **na mesma campanha**.
- Um código inexistente, de outra campanha ou do próprio e-mail que está se inscrevendo não gera
  erro nem crédito de indicação.
- O `token` secreto **não** é aceito como `referralToken`. Se for enviado, é tratado como
  inexistente.

A resposta continua a mesma: `{ sucesso, token, referralLink, totalEntries }`.

## Endpoints que exigem o `token` secreto (sem mudança)

`complete-entry`, `submit`, GraphQL `myEntries(token)`, `myReferrals(token)` e
`referralCount(token)`.

Se qualquer um deles receber um `referralToken`, a resposta tem de ser a mesma de um token
inexistente: falha ou lista vazia, sem dados.

## Teste de contrato (`qa-developer`)

1. A inscrição feita com o `referralToken` de A credita a indicação a A.
2. A inscrição feita com o `token` de A não credita indicação.
3. `complete-entry` e `myEntries` chamados com o `referralToken` de A não retornam dados de A.
