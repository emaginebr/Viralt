# Validação: feature 010

## T001: base antes da mudança

Mesmo código do `main` ao fim da feature 009 (merge `c05624c`, sem mudanças depois):

- `dotnet test`: 863 testes, 862 aprovados, 1 ignorado (S3Integration), 0 falhas.
- `npm test`: 33 arquivos, 421 testes aprovados.
- `npm run build`: ok.

## T002: receptor de e-mail falso

- `scratchpad/s3/fake-mailersend.cjs`: servidor node na porta 8025 que responde `202` com
  `x-message-id` em `POST /v1/email` e grava cada corpo; `GET /messages` lista, `DELETE /messages`
  limpa.
- `scratchpad/s3/docker-compose.mail.yml`: serviço `viralt-mail` (node 22) e, na API,
  `MailerSend__ApiUrl=http://viralt-mail:8025/v1/`, token de teste e
  `Frontend__BaseUrl=http://localhost:3000`. Nenhum e-mail real é enviado.

## T011: gate de design (aprovado)

Entregas: `docs/design/email/{pt,en,es}/` (layout + 8 modelos, HTML e texto), `docs/design/email/README.md`,
`docs/design/components.md` §34–§36, `docs/design/entry-methods.md` §11, mockups `entry-email-cards.html`
e `email-confirmation-pages.html`.

- axe-core 2.1 A/AA (rerodado na sessão principal, `scratchpad/axe/gate10.cjs`): 0 violações nos 2 mockups
  e nos 8 e-mails pt renderizados com os dados de exemplo, a 375 e 1280 px; sem rolagem horizontal;
  nenhum `{{` sobrando.
- E-mails: tabela, CSS inline, 600 px, link repetido em texto abaixo do botão, preheader, `lang`,
  versão texto; `password-changed` sem link de acesso direto; convite sem texto livre. **Aprovado.**
- Motor: o design usa também `{{^campo}}` (bloco invertido) e `{{campo|nl2br}}`/`bodyText`, já
  suportados pelo backend; extração de `<title>`, `preheader` e `reason` do miolo. **Aprovado.**
- Telas: estados `waitingEmail` e `inviteCapped`, contagem do reenvio anunciada só em 60/30/10 s,
  páginas com uma chamada só e foco no `h1`. **Aprovado.**
- Decisão do design aceita: com "Exigir confirmação de e-mail" ligada, "E-mail obrigatório" fica
  ligado e travado no passo Login (sem isso o participante ficaria sem tarefa possível).

## T042: Docker, receptor falso e fluxo de API (`scratchpad/s3/flow10.cjs`)

Ambiente: WSL2, `DB_PORT=5433`, `API_PORT=5001`, override `docker-compose.mail.yml` (receptor falso na
8025); migration `AddTransactionalEmails` aplicada na subida (`/health` ok). Nenhum e-mail real.

| Passo | Resultado |
|---|---|
| Conta demo (antiga) | `emailConfirmed: true` |
| Pré-visualização fora de Development | 404 |
| Cadastro de conta | 200, `emailConfirmed: false`, **1** e-mail `account-welcome`, nome `Olga <Org>` escapado no HTML |
| Reenvio logo após o cadastro | 429 `CONFIRMATION_RATE_LIMITED`, `retryAfterSeconds: 60` |
| Confirmar / de novo / adulterado | 200 / 400 `CONFIRMATION_LINK_USED` / 400 `INVALID_CONFIRMATION_LINK`; `me.emailConfirmed: true` |
| Trocar o e-mail da conta | `emailConfirmed: false`, e-mail `account-confirm-email` no endereço novo |
| Esqueci a senha (existente e inexistente) / redefinir | e-mail `password-reset` só para o existente / 204 + `password-changed` (link para `/account/recovery-password`, sem link de redefinição direto) |
| Trocar senha | 204 + 2º `password-changed` |
| Tarefa 50: segunda / diária | 400 / 400 |
| `complete-entry` 50 sem confirmar | `EMAIL_NOT_CONFIRMED` |
| `send-confirmation` / de novo | ok / `CONFIRMATION_RATE_LIMITED` (60 s) |
| E-mail do participante inscrito com `language: en` | "Confirm your email for …", `lang="en"`, link `/c/<slug>/confirm-email?code=` |
| `confirm-email` / de novo / inválido | +5 pontos / `CONFIRMATION_LINK_USED` / `INVALID_CONFIRMATION_LINK`; `myParticipant.emailVerified: true` |
| `send-confirmation` já confirmado / sem e-mail | `EMAIL_ALREADY_CONFIRMED` / `EMAIL_REQUIRED` |
| Campanha exige verificação: inscrição / tarefa antes / depois de confirmar | envia `participant-confirm-email` / `EMAIL_NOT_CONFIRMED` / ok |
| Indicação adiada | A tem 1 linha até B confirmar; 2 depois |
| Tarefa 51: obrigatória / limite 21 / `complete-entry` | 400 / 400 / `USE_INVITE_FORM` |
| Convite `[amigo, inválido, próprio, amigo em maiúsculas, já inscrito]` | `sent`, `INVALID_EMAIL`, `SELF`, `DUPLICATE`, `ALREADY_REGISTERED`; +2 pontos |
| 6 e-mails num envio | 400 |
| Mesmo amigo por outro participante | `ALREADY_INVITED`, `NO_INVITE_SENT` |
| Convite recebido | "Quel convidou você para …", link `/c/<slug>?ref=` |
| Amigo se inscreve | `myInvites`: `f1***@x.com`, `registered: true` |
| `referralLimit: 1`, dois convites | `sent`, `LIMIT_REACHED` |
| Boas-vindas com `<b>oi</b>` | assunto do organizador, HTML com `&lt;b&gt;oi&lt;/b&gt;`, link de indicação, sem bloco de confirmação |
| Boas-vindas + verificação, assunto vazio | **um** e-mail `participant-welcome` com assunto padrão e o link de confirmação |
| Sorteio e notificação | `winner-notification` no idioma do ganhador (en) |
| Todos os 13 e-mails | sem `{{`, com versão texto e com tag |

Regressão: `flow8.cjs` e `flow9.cjs` iguais ao fim da feature 009. O único desvio
("complete-entry tipo 3" vazio) foi o limite de 30/min por IP herdado do `flow8.cjs` rodado logo antes;
isolado, responde `REFERRAL_AUTOMATIC`.

## T043: axe e interface (`scratchpad/axe/ui10.cjs`)

| Tela | 375 px | 1280 px |
|---|---|---|
| Página pública com Confirmar e-mail e Convidar amigos, tom claro (inicial, link enviado, resultado do convite) | 0 | 0 |
| Página pública, tom escuro | 0 | 0 |
| Campanha que exige verificação (aviso + tarefas aguardando), claro e escuro | 0 | 0 |
| Página `/c/:slug/confirm-email` (válido e inválido) | 0 | 0 |
| Página `/account/confirm-email` (inválido) | 0 | 0 |
| Painel com o aviso "Confirme seu e-mail" (inicial e após reenvio com limite) | 0 | 0 |

- Sem rolagem horizontal.
- Enviar link: "Enviamos um link para o e-mail da sua inscrição." (após recarregar, o endereço não é
  conhecido pela página: `myParticipant` só traz `emailVerified`).
- Convite com 2 e-mails: foco em "Resultado do envio", "2 convites enviados: +6 pontos", status por e-mail.
- Aviso público "Confirme seu e-mail para começar…" e cartões com "Confirme seu e-mail para liberar esta
  tarefa.".
- Página de confirmação: link válido → h1 "E-mail confirmado!" com foco no h1; inválido → "Link inválido".
- Aviso do painel: reenvio logo após o cadastro → "Você já pediu vários links. Tente de novo em …"
  (o envio automático do cadastro ocupa a vaga de 1 por minuto).

## Observações

- O texto do limite ("Você já pediu vários links") aparece também no primeiro reenvio logo após o
  cadastro, porque o envio automático consome a vaga do minuto. Funciona, mas o texto poderia ser
  "Aguarde um minuto para pedir outro link" nesse caso.
- Depois de recarregar a página, o cartão de confirmação não mostra o endereço do participante
  (a API pública não devolve o e-mail; decisão de privacidade).
- O idioma do participante passou a ser enviado de fato no cadastro (o formulário chamava o serviço
  direto, sem `language`; corrigido pelo `react-developer`).

## T046: rodada final

- `dotnet test`: 1206 testes, 1205 aprovados, 1 ignorado (S3Integration), 0 falhas (antes: 862).
- `npm test`: 38 arquivos, 486 testes aprovados (antes: 421).
- `npm run build`: ok.
- Rodados em sequência (sem a falha por tempo vista na feature 009 quando os dois rodavam juntos).
