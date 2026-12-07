# Tasks: E-mails transacionais e métodos de pontuar por e-mail

**Input**: documentos de design em `specs/010-transactional-emails/`
**Prerequisites**: plan.md, spec.md, research.md (R1–R13), data-model.md, contracts/api.md,
contracts/frontend-ui.md, quickstart.md

**Tests**: incluídos. A constitution (Princípio V, checklist do backend) e o plano exigem testes
xUnit (`qa-developer`) e Vitest (`react-developer`).

**Agentes** (constitution, Princípio IV):

- `ux-designer` → `docs/design/` (layout e textos dos e-mails, cartões, páginas, avisos);
- `dotnet-developer` → `backend/` (código de produção e a pasta de modelos);
- `qa-developer` → `backend/Viralt.Tests/`;
- `react-developer` → `frontend/`;
- `analyst` → `docs/` (exceto design) e README;
- sessão principal → gate de design, Docker, receptor de e-mail falso, quickstart, axe e `specs/`.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: pode rodar em paralelo (arquivos diferentes, sem dependência pendente).
- **[Story]**: US1 (Confirmar e-mail), US2 (campanha exige verificação), US3 (convite por e-mail),
  US4 (confirmação da conta), US5 (senha), US6 (boas-vindas do participante), US7 (pasta de modelos).
- A US7 (modelos) é a base de todas: o motor e os modelos provisórios ficam na Foundational; a fase
  da US7 troca os provisórios pelos modelos do design e entrega a pré-visualização.

---

## Phase 1: Setup

- [X] T001 Confirmar a base: `dotnet test backend/Viralt.Tests`, `npm test` e `npm run build` em `frontend/` passando na branch `010-transactional-emails`; anotar os totais em `specs/010-transactional-emails/validation.md`
- [X] T002 [P] Criar o receptor de e-mail falso (servidor node que responde `202` com `x-message-id` em `POST /v1/email` e grava cada corpo JSON em arquivo) e o override do compose apontando `MailerSend__ApiUrl` para ele e `Frontend__BaseUrl=http://localhost:3000`, em `scratchpad/s3/fake-mailersend.cjs` e `scratchpad/s3/docker-compose.mail.yml`; registrar o uso em `specs/010-transactional-emails/validation.md`

---

## Phase 2: Foundational (bloqueia todas as histórias)

**⚠️ CRITICAL**: nenhuma história de frontend começa antes do gate T011.

### Design (`ux-designer`, em paralelo com o backend)

- [X] T003 [P] D1: layout de e-mail (tabela, CSS inline, 600 px, logo, botão CTA com o link também em texto, rodapé) e os textos finais dos 8 modelos (`account-welcome`, `account-confirm-email`, `password-reset`, `password-changed` em pt; `participant-confirm-email`, `participant-welcome`, `friend-invite`, `winner-notification` em pt, en e es), com os campos de `data-model.md`, em `docs/design/email/` (um `.html` por modelo e idioma + `README.md`)
- [X] T004 [P] D2: cartões públicos "Confirmar e-mail" (enviar link, enviado com reenvio após 60 s, sem e-mail, concluída) e "Convidar amigos por e-mail" (até 5 campos, resultado por e-mail, lista mascarada, pontos e limite), tons claro e escuro, em `docs/design/components.md` e `docs/design/mockups/entry-email-cards.html`
- [X] T005 [P] D3 + D4: páginas `/c/:slug/confirm-email` e `/account/confirm-email` (carregando, sucesso com pontos, vencido/usado/inválido com novo link), aviso do painel "Confirme seu e-mail" e aviso público da campanha que exige verificação, em `docs/design/components.md` e `docs/design/mockups/email-confirmation-pages.html`

### Base do backend (`dotnet-developer`)

- [X] T006 Tipos e dados:
  - `ConfirmEmail = 50` e `EmailInvite = 51` no enum, `Enabled` = 49 e `OnceOnlyTypes` += {50, 51} em `backend/Viralt.DTO/Campaign/EntryActionType.cs`;
  - modelos `EmailConfirmationToken` e `EmailInvite` (novos) em `backend/Viralt.Domain/Models/`; `EmailConfirmedAt` em `User.cs`; `EmailVerifiedAt` e `Language` em `Client.cs`;
  - mapeamentos em `backend/Viralt.Infra/Context/ViraltContext.cs` (nomes, tipos, índices e FKs de `data-model.md`) e migration `AddTransactionalEmails` em `backend/Viralt.Infra/Migrations/`, com `UPDATE users SET email_confirmed_at = created_at` para as contas existentes;
  - repositórios genéricos `IEmailConfirmationTokenRepository<T>`/`IEmailInviteRepository<T>` em `backend/Viralt.Infra.Interfaces/Repository/` e implementações em `backend/Viralt.Infra/Repository/`.
- [X] T007 Motor de modelos (R1, R2): `IEmailTemplateService` + `RenderedEmail` em `backend/Viralt.Infra.Interfaces/AppServices/IEmailTemplateService.cs`; `EmailTemplateService` (singleton, recursos embutidos, `{{campo}}` com HTML encode, `{{{campo}}}` cru, blocos `{{#campo}}…{{/campo}}`, `<title>` como assunto, fallback para `pt`, `EmailTemplateException` em campo ausente) em `backend/Viralt.Infra/AppServices/EmailTemplateService.cs`; `EmbeddedResource` de `EmailTemplates/**` em `backend/Viralt.Infra/Viralt.Infra.csproj`; modelos **provisórios** (texto simples, todos os campos) dos 8 ids em `backend/Viralt.Infra/EmailTemplates/{pt,en,es}/`
- [X] T008 Envio (R3, R4): `MailerSendAppService` alinhado à skill `dotnet-mailersend` (`MailerSendException` em 401/403/422/429/timeout, `From` da configuração, `tags`) em `backend/Viralt.Infra/AppServices/MailerSendAppService.cs` e DTOs em `backend/Viralt.DTO/MailerSend/`; `IEmailNotificationService`/`EmailNotificationService` (um método por mensagem, links a partir de `Frontend__BaseUrl`, `try/catch` com log sem link/token/corpo) em `backend/Viralt.Domain/Services/`; DI e policy `email` (10/min por IP) em `backend/Viralt.Application/Startup.cs`
- [X] T009 Confirmação de e-mail (R5): `IEmailConfirmationService`/`EmailConfirmationService` em `backend/Viralt.Domain/Services/` com `CreateToken(purpose, ownerId, email)` (código de 32 bytes Base64Url, SHA-256, 24 h, invalida anteriores) e `Consume(code)` (inválido/vencido/usado) e os códigos novos de R13 em `backend/Viralt.DTO/Campaign/EntryCompletionResult.cs` (ou classe `EmailCodes` em `backend/Viralt.DTO/Auth/`)

### Base do frontend (`react-developer`)

- [X] T010 [P] Catálogo e tipos: kinds `confirmEmail` (50) e `emailInvite` (51) em `frontend/src/types/entryAction.ts` e `frontend/src/Services/entryActionCatalog.ts` (`ENABLED_TYPES` = 49, sem Diária; 51 sem Obrigatória); `emailConfirmed` em `frontend/src/types/auth.ts`; `language` no cadastro de participante em `frontend/src/Services/publicService.ts`; i18n base (`cta` dos tipos 50/51 e códigos novos) em `frontend/public/locales/{pt,en,es}/translation.json`

### Gate

- [X] T011 Gate de design (sessão principal): revisar T003–T005 (e-mails: legíveis sem imagens, link em texto além do botão, contraste AA, `lang` no HTML, versão texto; telas: AA, `aria-live`, alvos ≥ 44 px, estado não só por cor; axe 0 nos mockups) e registrar em `specs/010-transactional-emails/validation.md`

**Checkpoint**: design aprovado, `dotnet build` ok, migration aplicada no Docker, `npm run build` ok.

---

## Phase 3: User Story 1 - Participante confirma o e-mail e ganha pontos (Priority: P1) 🎯 MVP

**Goal**: link de confirmação que confirma o e-mail na campanha e credita a tarefa 50.

**Independent Test**: campanha com "Confirmar e-mail" (5 pontos); pedir o link, abrir e conferir +5 e
"Concluída".

- [X] T012 [US1] Validador e serviço: tipo 50 sem Diária em `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs`; uma tarefa 50 por campanha em `backend/Viralt.Domain/Services/CampaignEntryService.cs`
- [X] T013 [US1] Regras do tipo 50 em `backend/Viralt.Domain/Services/EntryCompletionService.cs` (sem e-mail → `EMAIL_REQUIRED`; confirmado → credita uma vez; não confirmado → `EMAIL_NOT_CONFIRMED`) e método `ConfirmParticipantEmail(code)` que marca `email_verified`/`email_verified_at` e credita a tarefa 50 pelas regras de cumprimento, em `backend/Viralt.Domain/Services/EmailConfirmationService.cs`
- [X] T014 [US1] Endpoints `POST api/Public/send-confirmation` (policy `email`, 1/min por participante via `IMemoryCache`, `CONFIRMATION_RATE_LIMITED` + `retryAfterSeconds`) e `POST api/Public/confirm-email` (policy `auth`) em `backend/Viralt.API/Controllers/PublicController.cs`; `language` no `RegisterRequest`; GraphQL `myParticipant(token) { emailVerified }` em `backend/Viralt.GraphQL/Public/PublicQuery.cs`
- [X] T015 [P] [US1] Testes xUnit (`qa-developer`) em `backend/Viralt.Tests/Domain/Services/EmailConfirmationServiceTests.cs` e `backend/Viralt.Tests/API/Controllers/PublicControllerEmailTests.cs`: token com hash e 24 h; vencido/usado/adulterado; novo pedido invalida o anterior; crédito uma vez; campanha fechada confirma sem pontos; limite de 1/min; sem e-mail; já confirmado; `complete-entry` tipo 50 confirmado → credita; GraphQL `myParticipant`
- [X] T016 [US1] Cartão "Confirmar e-mail" em `frontend/src/Components/EntryMethodCard/ConfirmEmailCard.tsx` (estados `available`, `sent` com reenvio após 60 s, `noEmail`, `done`) e integração em `index.tsx`; `sendConfirmation`/`confirmParticipantEmail` em `frontend/src/Services/publicService.ts`; `myParticipant` no `frontend/src/Contexts/PublicCampaignContext.tsx`
- [X] T017 [US1] Página `frontend/src/Pages/ConfirmParticipantEmailPage/index.tsx` na rota `/c/:slug/confirm-email` (carregando, sucesso com pontos, vencido/usado/inválido com "pedir novo link", voltar à campanha) em `frontend/src/App.tsx`
- [X] T018 [P] [US1] Testes Vitest em `frontend/src/test/`: cartão (estados e reenvio), página de confirmação (sucesso e vencido)

**Checkpoint**: US1 funciona sozinha (quickstart passo 5).

---

## Phase 4: User Story 2 - Campanha que exige e-mail confirmado (Priority: P1)

**Goal**: "Exigir verificação de e-mail" passa a valer, com indicação adiada.

**Independent Test**: opção ligada; inscrição envia o link; tarefa recusada até confirmar; indicação
pontua só depois da confirmação do amigo.

- [X] T019 [US2] Regra 4b (`EMAIL_NOT_CONFIRMED` com campanha que exige verificação, exceto tipo 50) em `backend/Viralt.Domain/Services/EntryCompletionService.cs` (vale para `complete-entry`, `submit-entry` e `invite-friends`)
- [X] T020 [US2] Inscrição em `backend/Viralt.API/Controllers/PublicController.cs`: com verificação exigida, envia a confirmação e não chama `CreditReferral`; `confirm-email` processa a indicação pendente do confirmado (`CreditReferral` para a `Referral` sem `entry_id`) em `backend/Viralt.Domain/Services/EmailConfirmationService.cs`
- [X] T021 [P] [US2] Testes xUnit (`qa-developer`): tarefa recusada sem confirmação (complete e submit), tipo 50 continua permitido, inscrição envia o e-mail, indicação adiada e creditada na confirmação, sem verificação exigida nada muda, em `backend/Viralt.Tests/Domain/Services/EmailVerificationRequiredTests.cs`
- [X] T022 [US2] Aviso público "Confirme seu e-mail para começar a ganhar pontos" com reenvio e estado `waitingEmail` nos cartões, em `frontend/src/Components/CampaignPageView/index.tsx` e `frontend/src/Services/entryMethodState.ts`, com teste Vitest em `frontend/src/test/`

**Checkpoint**: US2 funciona sozinha (quickstart passo 6).

---

## Phase 5: User Story 3 - Convidar amigos por e-mail (Priority: P1)

**Goal**: convites enviados pelo Viralt, pontos por convite enviado, limites contra abuso.

**Independent Test**: convidar 2 e-mails válidos → 2 convites, pontos de 2, lista com os dois
mascarados.

- [X] T023 [US3] Validador (tipo 51: sem Diária, sem Obrigatória, `referralLimit` 1–20) em `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs`; uma tarefa 51 por campanha em `CampaignEntryService.cs`; `complete-entry` tipo 51 → `USE_INVITE_FORM`
- [X] T024 [US3] `IEmailInviteService`/`EmailInviteService` em `backend/Viralt.Domain/Services/EmailInviteService.cs`: regras de cumprimento, até 5 e-mails, validações por e-mail na ordem do contrato, limite de 20 e de convites que pontuam, gravação de convite + `client_entries` e envio por e-mail com desfazer em falha (`SEND_FAILED`), `NO_INVITE_SENT`; consulta `ListByClient` em `backend/Viralt.Infra/Repository/EmailInviteRepository.cs`
- [X] T025 [US3] Endpoint `POST api/Public/invite-friends` (policy `email`) em `backend/Viralt.API/Controllers/PublicController.cs`; `registered_client_id` preenchido na inscrição; GraphQL `myInvites(token) { maskedEmail createdAt registered }` em `backend/Viralt.GraphQL/Public/PublicQuery.cs`
- [X] T026 [P] [US3] Testes xUnit (`qa-developer`) em `backend/Viralt.Tests/Domain/Services/EmailInviteServiceTests.cs`: cada status por e-mail, limites (5 por envio, 20 por campanha, `referralLimit`), um convite por e-mail por campanha entre participantes, falha de envio desfaz convite e pontos, inscrito marca `registered`, e-mail mascarado no GraphQL, validador e duplicidade da tarefa
- [X] T027 [US3] Formulário de convite em `frontend/src/Components/EntryMethodCard/InviteFriendsForm.tsx` (até 5 campos, resultado por e-mail em lista com texto, lista "Convites enviados", pontos e limite) e `inviteFriends`/`myInvites` em `frontend/src/Services/publicService.ts`; campo "Convites que pontuam" em `frontend/src/Pages/CampaignBuilderPage/steps/EntryKindFields.tsx` e validação em `frontend/src/Services/entryMethodValidation.ts`
- [X] T028 [P] [US3] Testes Vitest: formulário (adicionar/remover campos, resultado misto, limite), campo do construtor

**Checkpoint**: US3 funciona sozinha (quickstart passo 7).

---

## Phase 6: User Story 7 - Pasta de modelos de e-mail (Priority: P1)

**Goal**: modelos finais do design, pré-visualização e documentação da pasta.

**Independent Test**: `GET api/dev/email-preview/{id}?lang=` abre os 8 modelos nos idiomas, sem `{{`.

- [X] T029 [US7] Converter os e-mails aprovados em T003 para a pasta `backend/Viralt.Infra/EmailTemplates/{pt,en,es}/` (`_layout.html/.txt` e `{id}.html/.txt`), substituindo os provisórios, e escrever `backend/Viralt.Infra/EmailTemplates/README.md` (lista de modelos, campos, dados de exemplo, como editar)
- [X] T030 [US7] Endpoint `GET api/dev/email-preview/{templateId}?lang=&format=html|text` só em Development, com os dados de exemplo do README, em `backend/Viralt.API/Controllers/DevEmailPreviewController.cs`
- [X] T031 [P] [US7] Testes xUnit (`qa-developer`) em `backend/Viralt.Tests/Infra/AppServices/EmailTemplateServiceTests.cs`: todos os modelos × idiomas renderizam sem `{{` e com assunto; escape de `<`, `&`, aspas; `{{{ }}}` cru; bloco opcional; campo ausente → exceção; idioma desconhecido → `pt`; versão texto presente

**Checkpoint**: US7 completa (quickstart passo 1).

---

## Phase 7: User Story 4 - Organizador confirma o e-mail da conta (Priority: P2)

**Goal**: boas-vindas com link, reenvio, troca de e-mail, aviso no painel, sem bloqueio.

**Independent Test**: cadastrar, receber o link, ver o aviso, confirmar e ver o aviso sumir.

- [X] T032 [US4] `AuthService` (skill `dotnet-auth`) em `backend/Viralt.Domain/Services/AuthService.cs`: cadastro envia `account-welcome`; `emailConfirmed` em login/`me`; troca de e-mail zera `email_confirmed_at` e envia `account-confirm-email`; `ConfirmEmailAsync(code)` e `ResendConfirmationAsync(userId)` (1/min e 5/h via `IMemoryCache`, `EMAIL_ALREADY_CONFIRMED`)
- [X] T033 [US4] Endpoints `POST api/auth/confirm-email` (anônimo, policy `auth`) e `POST api/auth/resend-confirmation` (Bearer, policy `email`, `429` com `retryAfterSeconds`) em `backend/Viralt.API/Controllers/AuthController.cs`; DTOs em `backend/Viralt.DTO/Auth/`
- [X] T034 [P] [US4] Testes xUnit (`qa-developer`) em `backend/Viralt.Tests/Domain/Services/AuthServiceEmailTests.cs`: cadastro envia um e-mail; falha de envio não derruba o cadastro; confirmar; vencido/usado; reenvio com limites; troca de e-mail; conta antiga confirmada; nenhuma rota bloqueada
- [X] T035 [US4] `emailConfirmed` no `frontend/src/Contexts/AuthContext.tsx`; aviso `frontend/src/Components/EmailConfirmationBanner/index.tsx` no layout do painel com reenvio; página `frontend/src/Pages/ConfirmAccountEmailPage/index.tsx` em `/account/confirm-email`; mensagem na edição de conta ao trocar o e-mail; `confirmEmail`/`resendConfirmation` em `frontend/src/Services/authService.ts`
- [X] T036 [P] [US4] Testes Vitest: aviso aparece/some, reenvio com 429, página de confirmação

**Checkpoint**: US4 funciona sozinha (quickstart passos 2 e 3).

---

## Phase 8: User Story 5 - Senha: redefinição com modelo e aviso de alteração (Priority: P2)

- [X] T037 [US5] `ForgotPasswordAsync` passa a usar `EmailNotificationService.SendPasswordResetAsync` (remove `BuildResetMail`), `ChangePasswordAsync` e `ResetPasswordAsync` enviam `password-changed` após sucesso, policy `email` somada em `forgot-password`, em `backend/Viralt.Domain/Services/AuthService.cs` e `backend/Viralt.API/Controllers/AuthController.cs`
- [X] T038 [P] [US5] Testes xUnit (`qa-developer`): resposta igual para e-mail existente e inexistente, e-mail de redefinição pelo modelo, aviso após troca e após redefinição, aviso sem link de acesso direto, falha de envio não muda a resposta, em `backend/Viralt.Tests/Domain/Services/AuthServiceEmailTests.cs`

**Checkpoint**: US5 (quickstart passo 4).

---

## Phase 9: User Story 6 - Boas-vindas do participante (Priority: P3)

- [X] T039 [US6] Inscrição envia `participant-welcome` (texto do organizador como texto puro, link de indicação, bloco de confirmação quando a campanha exige verificação; sem boas-vindas e com verificação → só `participant-confirm-email`; assunto vazio → padrão) em `backend/Viralt.Domain/Services/EmailNotificationService.cs` e `PublicController.cs`; `WinnerService` passa a usar `SendWinnerNotificationAsync` com `await` em `backend/Viralt.Domain/Services/WinnerService.cs`
- [X] T040 [P] [US6] Testes xUnit (`qa-developer`): um e-mail só com boas-vindas + verificação; `<b>` literal; idioma do participante com fallback para a campanha; ganhador pelo modelo, em `backend/Viralt.Tests/Domain/Services/EmailNotificationServiceTests.cs`

**Checkpoint**: US6 (quickstart passos 8 e 9).

---

## Phase 10: Polish & Cross-Cutting

- [X] T041 Textos finais em pt, en e es (cartões, páginas, avisos, erros `entryMethod.errors.*` e `auth.errors.*`) em `frontend/public/locales/{pt,en,es}/translation.json`; testes do catálogo (49 disponíveis) em `frontend/src/test/` (`react-developer`)
- [X] T042 Docker + receptor falso + quickstart (sessão principal): fluxo de API em `scratchpad/s3/flow10.cjs` lendo os links dos e-mails gravados; regressão `flow8.cjs` e `flow9.cjs`; falha do provedor; registrar em `specs/010-transactional-emails/validation.md`
- [X] T043 axe (sessão principal, `scratchpad/axe/ui10.cjs`): cartões 50/51, aviso de verificação, páginas de confirmação, aviso do painel, a 375 e 1280 px → 0 violações; registrar em `validation.md`
- [X] T044 [P] Documentação (`analyst`): `docs/EMAILS.pt-BR.md` (novo: lista de e-mails, quando cada um sai, pasta e edição de modelos, links e validade, limites, falhas), `docs/METODOS_DE_PONTUAR.pt-BR.md` (tipos 50 e 51, verificação exigida, indicação adiada) e `README.md`
- [X] T045 [P] `CLAUDE.md` (sessão principal): e-mails transacionais (pasta de modelos, `IEmailTemplateService`, `IEmailNotificationService`, confirmação, policy `email`) e os 49 tipos
- [X] T046 Rodada final: `dotnet test`, `npm test`, `npm run build`; totais em `validation.md`; marcar as tarefas

---

## Dependencies & Execution Order

- **Setup (T001–T002)** → **Foundational (T003–T011)**. No backend: T006 → T007 → T008 → T009. T010
  depende só do contrato. O gate T011 bloqueia o frontend das histórias e a conversão dos modelos
  (T029); o backend das histórias pode começar após T009.
- **Backend das histórias em sequência no mesmo agente** (arquivos compartilhados: `PublicController`,
  `EntryCompletionService`, `CampaignEntryValidator`, `AuthService`): T012–T014 → T019–T020 →
  T023–T025 → T032–T033 → T037 → T039; depois T029–T030 (precisa do gate).
- Testes xUnit [P] de cada história em paralelo com o frontend da mesma história.
- **Frontend**: T016–T017 → T022 → T027 → T035 → T041 (mesmos arquivos de cartão/contexto).
- **Polish**: T042–T046 depois das histórias; T044 e T045 em paralelo.

### Parallel Opportunities

- T003, T004, T005 (design) ∥ T006–T009 (backend) ∥ T010 (frontend base) ∥ T002 (receptor falso).
- Depois de cada bloco de backend, `qa-developer` testa enquanto `react-developer` faz a tela.
- Exemplo US3: após T025, T026 (xUnit) ∥ T027 (formulário).

## Implementation Strategy

1. **MVP**: Setup + Foundational + US1 (Confirmar e-mail), que já entrega a pasta de modelos com o
   motor, o envio padronizado e o primeiro método de pontuar por e-mail.
2. **Incremento 2**: US2 (verificação exigida) e US3 (convites), que fecham os métodos de pontuar.
3. **Incremento 3**: US7 (modelos finais e pré-visualização), US4 e US5 (conta e senha), US6.
4. Cada checkpoint é validado pelo passo correspondente do `quickstart.md`.
