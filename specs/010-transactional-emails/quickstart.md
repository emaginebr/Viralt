# Quickstart: validar a feature 010

Ambiente: Docker no WSL2 (`DB_PORT=5433`, `API_PORT=5001`, `VITE_API_URL=http://localhost:5001`,
`DB_MIGRATE_ON_STARTUP=true`) e um **receptor de e-mail falso**: a `MailerSend__ApiUrl` aponta para
um servidor local que grava cada requisição (script no scratchpad), para ler os links sem enviar
e-mail de verdade. Conta `demo@viralt.local` / `Demo1234!`.

1. **Modelos**: `GET /api/dev/email-preview/{id}?lang=pt|en|es` abre cada um dos 8 modelos sem `{{`.
2. **Conta nova**: cadastrar → 1 e-mail `account-welcome` com link; `me.emailConfirmed=false`;
   reenviar 2× em 1 min → 2º com `429`; abrir o link → confirmado; abrir de novo →
   `CONFIRMATION_LINK_USED`. Conta demo antiga → `emailConfirmed=true`.
3. **Trocar e-mail da conta** → `emailConfirmed=false` e e-mail novo com link.
4. **Senha**: `forgot-password` → e-mail `password-reset`; redefinir → e-mail `password-changed`;
   `change-password` → `password-changed`.
5. **Confirmar e-mail (tipo 50)**: campanha com a tarefa (5 pontos); participante pede link → e-mail
   `participant-confirm-email` no idioma da inscrição; abrir → +5 pontos; `complete-entry` de novo →
   já cumprida; segundo pedido em 1 min → `CONFIRMATION_RATE_LIMITED`; link adulterado →
   `INVALID_CONFIRMATION_LINK`.
6. **Campanha exige verificação**: inscrição envia a confirmação; `complete-entry` de outra tarefa →
   `EMAIL_NOT_CONFIRMED`; amigo inscrito pelo link de A → A sem pontos até o amigo confirmar; amigo
   confirma → A recebe os pontos da indicação.
7. **Convite (tipo 51)**: convidar `[válido, inválido, próprio, válido repetido]` → 1 `sent`, demais
   com o status certo, pontos de 1 convite; o mesmo e-mail por outro participante →
   `ALREADY_INVITED`; 21º convite → `LIMIT_REACHED`; o amigo se inscreve → `myInvites.registered=true`.
8. **Boas-vindas**: ligar com texto contendo `<b>oi</b>` → e-mail com o texto literal e o link de
   indicação; com verificação também ligada → um único e-mail com os dois.
9. **Ganhador**: sortear e notificar → e-mail `winner-notification`.
10. **Falha do provedor**: com `MailerSend__ApiToken` vazio, cadastro e inscrição seguem com `200` e
    o erro fica no log (sem link nem token); o convite volta `SEND_FAILED`, sem pontos.
11. **axe**: cartões 50/51, aviso de verificação, páginas de confirmação e aviso do painel, a 375 e
    1280 px → 0 violações.
12. **Testes**: `dotnet test`, `npm test`, `npm run build`; regressão `flow8.cjs` e `flow9.cjs`.
