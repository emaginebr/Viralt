# Research: feature 010 (e-mails transacionais e métodos de pontuar por e-mail)

## Estado atual (levantado no código)

- `IMailerSendAppService.SendMail(MailerInfo)` → `bool` (`backend/Viralt.Infra/AppServices/MailerSendAppService.cs`),
  com `MailerSendSetting` (token, remetente, URL) e `IHttpClientFactory`. Só dois usos:
  - `AuthService.ForgotPasswordAsync`: HTML e texto montados no código (`BuildResetMail`), link
    `{Frontend__BaseUrl}/account/reset-password?...`, falha registrada no log sem mudar a resposta;
  - `WinnerService`: aviso ao ganhador, também montado no código, chamado de forma síncrona
    (`GetAwaiter().GetResult()`).
- `users` não tem estado de e-mail confirmado. `clients.email_verified` existe, mas nada o altera.
- `campaigns.require_email_verification`, `welcome_email_enabled/subject/body` e `campaigns.language`
  existem e são editáveis no construtor, mas nenhum código os usa no envio.
- O enum `EntryActionType` vai até 49.

## R1. Pasta de modelos: `backend/Viralt.Infra/EmailTemplates/`, recursos embutidos

- **Decision**: os modelos ficam em `backend/Viralt.Infra/EmailTemplates/{idioma}/` (`pt`, `en`, `es`):
  - `_layout.html` e `_layout.txt` por idioma (logo, cores do Viralt, rodapé traduzido);
  - para cada mensagem, `{id}.html` (o `<title>` é o assunto) e `{id}.txt`.

  São recursos embutidos (`EmbeddedResource`) no `Viralt.Infra`, carregados uma vez e guardados em
  memória. Um `README.md` na pasta lista os modelos, os campos de cada um e como editar.
- **Rationale**: a constitution manda todo código do backend em `backend/` e proíbe código fora da
  pasta do componente; embutir evita depender do sistema de arquivos no container. Arquivos `.html`
  e `.txt` simples são revisáveis em PR por quem não programa.
- **Alternatives**:
  - Modelos no painel da MailerSend (`template_id` + `personalization`): descartado, o usuário pediu
    uma pasta versionada no projeto, e o texto ficaria fora do Git.
  - Pasta na raiz (`email-templates/`): descartado, a raiz não recebe código de componente.
  - Razor/Scriban: dependência nova sem necessidade; a substituição de campos é simples.

## R2. Motor de modelo: substituição de `{{campo}}` com escape, falha em campo ausente

- **Decision**: `IEmailTemplateService.Render(string templateId, string language, IReadOnlyDictionary<string, string> fields)` →
  `RenderedEmail { Subject, Html, Text }` (contrato em `Viralt.Infra.Interfaces`, implementação em
  `Viralt.Infra/AppServices/EmailTemplateService.cs`).
  - `{{campo}}` no HTML → valor com `WebUtility.HtmlEncode`; no texto e no assunto → valor puro.
  - `{{{campo}}}` (três chaves) → HTML já seguro gerado pelo próprio serviço (só para o miolo inserido
    no layout e para parágrafos do texto do organizador, convertidos com escape e `<br>`).
  - Blocos opcionais `{{#campo}}…{{/campo}}`: aparecem só se o campo vier preenchido (ex.: bloco de
    confirmação dentro das boas-vindas do participante).
  - Campo usado no modelo e ausente nos dados → `EmailTemplateException` (nunca sai `{{x}}` visível).
  - Idioma sem o modelo → cai para `pt`.
- **Rationale**: cobre os 8 modelos sem biblioteca nova; o escape padrão evita injeção pelo nome do
  participante ou pelo texto do organizador.

## R3. Envio: serviço de domínio `IEmailNotificationService`, falha nunca derruba a ação

- **Decision**: um serviço de domínio (`Viralt.Domain/Services/EmailNotificationService.cs`) com um
  método por mensagem (`SendAccountWelcomeAsync`, `SendAccountConfirmationAsync`,
  `SendPasswordResetAsync`, `SendPasswordChangedAsync`, `SendParticipantConfirmationAsync`,
  `SendParticipantWelcomeAsync`, `SendFriendInviteAsync`, `SendWinnerNotificationAsync`). Ele monta os
  campos, chama o `IEmailTemplateService` e o `IMailerSendAppService`.
  - Nos fluxos do usuário (cadastro, inscrição, troca de senha, convite), o envio roda **depois** de
    gravar e é protegido por `try/catch` com log (`LogError` com o tipo de mensagem e o id, nunca o
    link, o token nem o corpo). A resposta da ação não muda (FR-016).
  - Redefinição de senha e aviso ao ganhador mudam só a origem do conteúdo; o comportamento atual se
    mantém.
- **Rationale**: tira o texto de e-mail dos serviços de negócio (SC-001) e concentra o tratamento de
  falha num lugar.
- **Alternatives**: fila no `Viralt.BackgroundService`: mais robusto para volume, mas exige tabela de
  fila e worker em produção; o volume desta feature (1 a 5 e-mails por ação) cabe no envio direto.
  Fica como evolução.

## R4. Alinhar o `MailerSendAppService` à skill `dotnet-mailersend`

- **Decision**: manter a interface pública (`SendMail(MailerInfo)`), mas passar a lançar
  `MailerSendException` em 401/403/422/429/timeout em vez de devolver `false`, preencher `From` pela
  configuração e enviar `tags` (id do modelo) para rastrear no painel da MailerSend. O `WinnerService`
  passa a usar `await` (sem `GetAwaiter().GetResult()` no fluxo novo).
- **Rationale**: a skill é a referência do projeto para MailerSend e proíbe engolir erro; o
  `EmailNotificationService` decide o que fazer com a exceção.

## R5. Token de confirmação de e-mail: tabela única, hash SHA-256, 24 h, uso único

- **Decision**: tabela `email_confirmation_tokens` para organizador **e** participante:
  - `purpose` 1 = conta (`user_id`), 2 = participante (`client_id`);
  - `email` normalizado no momento do pedido (se o e-mail mudar depois, o token não confirma o novo);
  - `token_hash` = SHA-256 do código aleatório de 32 bytes (Base64Url), como já é feito no
    `password_reset_tokens`; o link leva o código, o banco só o hash;
  - `expires_at` = criação + 24 h, `used_at`; pedir um novo link invalida os anteriores do mesmo dono.
- **Links**:
  - organizador: `{Frontend__BaseUrl}/account/confirm-email?code=…`;
  - participante: `{Frontend__BaseUrl}/c/{slug}/confirm-email?code=…`.
- **Rationale**: mesmo padrão já revisado da redefinição de senha.

## R6. Organizador: e-mail confirmado sem bloqueio

- **Decision**: coluna `users.email_confirmed_at` (nula = não confirmado). A migration preenche com
  `created_at` todas as contas existentes (FR-005). `PUT api/auth/me` com e-mail diferente zera a
  coluna e envia nova confirmação. `GET api/auth/me` e o login devolvem `emailConfirmed`.
  Nenhuma rota passa a exigir confirmação (clarificação Q2).
- Endpoints: `POST api/auth/confirm-email` (anônimo, `{ code }`) e `POST api/auth/resend-confirmation`
  (autenticado). Limites do reenvio: 1 por minuto e 5 por hora por usuário (`IMemoryCache`, chave
  `email-confirm:user:{id}`), além da policy de IP (R9).
- Boas-vindas da conta = um e-mail (`account-welcome`) com o link; reenvio e troca de e-mail usam
  `account-confirm-email`.

## R7. Participante: confirmação, tarefa "Confirmar e-mail" e campanha que exige verificação

- **Decision**:
  - Colunas novas em `clients`: `email_verified_at` e `language` (`pt`/`en`/`es`, enviado pelo
    frontend na inscrição; idioma dos e-mails do participante, com fallback para `campaigns.language`
    e depois `pt`).
  - `POST api/Public/send-confirmation` (`{ token }`): gera o token e envia
    `participant-confirm-email`. Limite de 1 por minuto por participante (`IMemoryCache`) e a policy de
    IP. Participante sem e-mail → `EMAIL_REQUIRED`; já confirmado → `EMAIL_ALREADY_CONFIRMED`.
  - `POST api/Public/confirm-email` (`{ code }`): valida o token, marca `email_verified = true` e
    `email_verified_at`, e então, na mesma operação:
    1. credita a tarefa **Confirmar e-mail** (tipo 50), se a campanha tiver, pelas regras do
       `EntryCompletionService` (campanha aberta, obrigatória primeiro, desbloqueio, uma vez só);
    2. se a campanha exige verificação, processa a indicação pendente desse participante
       (`CreditReferral` para quem o indicou, ver R8).
    Resposta: `{ sucesso, campaignSlug, entriesEarned, totalEntries }` ou o código do erro
    (`INVALID_CONFIRMATION_LINK`, `CONFIRMATION_LINK_EXPIRED`, `CONFIRMATION_LINK_USED`).
  - Tipo 50 no `complete-entry`: se o participante já está confirmado, credita direto (tarefa
    adicionada depois da confirmação); senão, recusa com `EMAIL_NOT_CONFIRMED` (o cartão então mostra
    "Enviar link de confirmação").
  - Campanha com `require_email_verification`: a inscrição envia a confirmação sem pedido (no mesmo
    e-mail das boas-vindas, se ligadas); `complete-entry` e `submit-entry` recusam qualquer tarefa
    (exceto o tipo 50, que segue a regra acima) com `EMAIL_NOT_CONFIRMED` enquanto o participante não
    confirmar. Nova regra entra no `EntryCompletionService` logo depois de "campanha aberta".
  - Participante saber se está confirmado: GraphQL público `myParticipant(token) { emailVerified }`.
- **Rationale**: um token por participante e campanha; a confirmação vale para a campanha toda
  (FR-009). Creditar na confirmação dá o retorno imediato pedido (SC-002).

## R8. Indicação adiada quando a campanha exige verificação

- **Decision**: no `register`, se a campanha exige verificação, a `Referral` é registrada como hoje,
  mas o `CreditReferral` **não** é chamado. No `confirm-email` do indicado, chama-se
  `CreditReferral(referrerId, campaignId, referralId)` para a `Referral` dele ainda sem `entry_id`. As
  regras do crédito são avaliadas nesse momento (tarefa liberada para quem indicou, limite).
- **Rationale**: FR-011 sem crédito retroativo amplo; só o evento de confirmação dispara.

## R9. Convidar amigos por e-mail (tipo 51): pontos no envio

- **Decision**:
  - Tabela `email_invites` (`campaign_id`, `client_id` de quem convidou, `email` normalizado,
    `created_at`, `registered_client_id` nulo). Índice único `(campaign_id, email)`: um convite por
    e-mail por campanha (FR-012).
  - `POST api/Public/invite-friends` (`{ token, entryId, emails: string[] }`): passa pelas regras de
    cumprimento (1–8, inclusive a verificação de e-mail da campanha); depois, para cada e-mail
    (máximo 5 por chamada): normaliza, valida formato, recusa o próprio, os repetidos na lista, os já
    convidados na campanha, os já inscritos e os acima do limite (20 por participante por campanha e
    `campaign_entries.referral_limit` reaproveitado como "convites que pontuam", 1–20, nulo = 20).
    Para cada aceito: grava o convite, envia `friend-invite` com o link de indicação e grava uma linha
    em `client_entries` (pontos da tarefa) — tudo do mesmo e-mail na mesma transação; se o envio
    falhar, o convite e os pontos daquele e-mail são desfeitos e ele volta como `SEND_FAILED`.
  - Resposta: `{ sucesso, results: [{ email, status: "sent" | "INVALID_EMAIL" | "SELF" | "DUPLICATE" |
    "ALREADY_INVITED" | "ALREADY_REGISTERED" | "LIMIT_REACHED" | "SEND_FAILED" }], entriesEarned,
    totalEntries }`. Nenhum e-mail aceito → `sucesso: false`, `code: NO_INVITE_SENT`.
  - `register`: se o e-mail inscrito tem convite na campanha, preenche `registered_client_id`.
  - Listagem para o cartão: GraphQL público `myInvites(token) { maskedEmail createdAt registered }`
    (o e-mail sai mascarado, `an***@gmail.com`, nunca inteiro).
  - Tipo 51 no `complete-entry` → `USE_INVITE_FORM`; não pode ser diário nem obrigatório; um por
    campanha (`DUPLICATE_INVITE_ENTRY`).
- **Rationale**: clarificação Q1 (pontos no envio); a consistência por e-mail evita pontos sem
  convite enviado. O convite não tem texto livre (assunção da spec).

## R10. Limites de envio por IP

- **Decision**: policy nova `email` (10 por minuto por IP, janela fixa) em `send-confirmation`,
  `invite-friends`, `auth/resend-confirmation` e `auth/forgot-password` (que hoje usa `auth`; passa a
  ter as duas). `confirm-email` (público e da conta) usa a policy `auth` (10/min por IP), para conter
  tentativa de adivinhar código.

## R11. Boas-vindas do participante

- **Decision**: na inscrição com e-mail e `welcome_email_enabled`, envia `participant-welcome` com o
  assunto e o texto do organizador (texto puro: escape e quebras de linha viram `<br>`), o link de
  indicação e, se a campanha exige verificação, o bloco de confirmação (um e-mail só, US6-3). Sem
  boas-vindas ligadas e com verificação exigida, envia só `participant-confirm-email`. Assunto vazio →
  assunto padrão do modelo.

## R12. Pré-visualização dos modelos

- **Decision**: endpoint `GET api/dev/email-preview/{templateId}?lang=pt&format=html|text`, registrado
  **só em Development**, que renderiza o modelo com os dados de exemplo declarados no `README.md` da
  pasta. Um teste unitário renderiza todos os modelos em todos os idiomas com esses dados e falha se
  sobrar `{{`.
- **Rationale**: US7 pede pré-visualização; não expõe nada em produção.

## R13. Novos códigos

`EMAIL_NOT_CONFIRMED`, `EMAIL_ALREADY_CONFIRMED`, `INVALID_CONFIRMATION_LINK`,
`CONFIRMATION_LINK_EXPIRED`, `CONFIRMATION_LINK_USED`, `CONFIRMATION_RATE_LIMITED`
(com `retryAfterSeconds`), `USE_INVITE_FORM`, `NO_INVITE_SENT`, `DUPLICATE_INVITE_ENTRY`, e os status
por e-mail do convite (R9). `EMAIL_REQUIRED` (feature 009) é reaproveitado.
