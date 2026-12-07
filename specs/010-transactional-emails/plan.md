# Implementation Plan: E-mails transacionais e métodos de pontuar por e-mail

**Branch**: `010-transactional-emails` | **Date**: 2026-12-07 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/010-transactional-emails/spec.md`

## Summary

- **Pasta de modelos** `backend/Viralt.Infra/EmailTemplates/{pt,en,es}/` com layout comum e 8 modelos
  (HTML + texto), recursos embutidos, renderizados por `IEmailTemplateService` (`{{campo}}` com escape,
  blocos opcionais, erro em campo ausente). Todos os e-mails passam por eles, inclusive os dois
  existentes (redefinição de senha e ganhador).
- **Envio** centralizado em `IEmailNotificationService` (domínio), com o `MailerSendAppService` alinhado
  à skill `dotnet-mailersend` (exceções em vez de `false`, tags). Falha de envio nunca derruba a ação
  principal.
- **Organizador**: boas-vindas com link de confirmação, reenvio limitado, nova confirmação ao trocar o
  e-mail, aviso de senha alterada; nada é bloqueado sem confirmação (Q2). Contas antigas confirmadas
  pela migration.
- **Participante**: link de confirmação (24 h, uso único) que confirma o e-mail na campanha e credita
  a tarefa **Confirmar e-mail (50)**; a opção "Exigir verificação de e-mail" passa a valer
  (tarefas travadas e indicação adiada até confirmar); boas-vindas da campanha enviadas.
- **Convidar amigos por e-mail (51)**: até 5 por envio, 20 por participante, um por destinatário por
  campanha; pontos por convite enviado (Q1).
- Catálogo: 49 tipos disponíveis (só 14 e 15 continuam "Em breve").

## Technical Context

**Language/Version**: C# / .NET 8 (backend); TypeScript 5 / React 18 (frontend).
**Primary Dependencies**: EF Core 9, FluentValidation, HotChocolate, ASP.NET RateLimiting,
`IMemoryCache`, MailerSend (REST, `IHttpClientFactory`); Vite 6, Tailwind 4, Radix, i18next.
**Storage**: PostgreSQL — migration `AddTransactionalEmails` (tabelas `email_confirmation_tokens` e
`email_invites`; colunas `users.email_confirmed_at`, `clients.email_verified_at`, `clients.language`).
Modelos de e-mail como recursos embutidos do `Viralt.Infra`.
**Testing**: xUnit + Moq (renderização de todos os modelos, fluxos de confirmação, convite, regras);
Vitest; axe; fluxo de API com receptor de e-mail falso.
**Target Platform**: API em container (1 réplica) e SPA em nginx no cluster k8s.
**Project Type**: web (backend + frontend).
**Performance Goals**: ações com envio (cadastro, inscrição, convite de até 5) em menos de 3 s com o
provedor normal; timeout do envio já configurado no `HttpClient` da MailerSend.
**Constraints**: nenhum texto de e-mail no código de negócio; tokens só como hash; nada de token, link
ou corpo de e-mail no log; WCAG 2.1 AA; i18n pt/en/es; valores do enum nunca reutilizados; envio sem
serviço intermediário (constitution V).
**Scale/Scope**: 8 modelos × até 3 idiomas; 2 tipos de ação; 1 migration; 7 endpoints novos
(auth: confirm-email, resend-confirmation; Public: send-confirmation, confirm-email, invite-friends;
dev: email-preview; GraphQL: myParticipant, myInvites); 1 policy de rate limit; 2 cartões, 2 páginas
de confirmação e 2 avisos no frontend.

Sem NEEDS CLARIFICATION: as duas dúvidas da spec foram respondidas (1: B, 2: B) e as decisões técnicas
estão em `research.md` (R1–R13).

## Constitution Check

| Princípio | Verificação | Status |
|---|---|---|
| I. Skills | `dotnet-architecture` (entidades, migration, serviços), `dotnet-auth` (confirmação da conta junto do fluxo JWT existente), `dotnet-mailersend` (envio), `dotnet-fluent-validation`, `dotnet-graphql`, `dotnet-test`; `react-architecture` não se aplica (sem entidade nova no frontend) | ✅ |
| II. Regras gerais | sem secrets novos (usa `MailerSend__*` e `Frontend__BaseUrl` existentes); sessão principal só em `specs/` e `CLAUDE.md`; commits `fix:` só quando pedidos | ✅ |
| III. Estrutura | modelos dentro de `backend/` (não na raiz); design em `docs/design/email/` | ✅ |
| IV. Agentes | `ux-designer` (layout e textos dos e-mails, cartões, páginas) → gate → `dotnet-developer` (modelos finais na pasta e backend) e `react-developer` → `qa-developer` → `analyst` | ✅ |
| V. Backend — integrações | e-mail só via `IMailerSendAppService`; config por `Secao__Chave`; falhas viram exceção clara e são registradas | ✅ |
| V. Backend — segurança | tokens com hash SHA-256 e uso único; nunca logados; endpoints anônimos limitados por IP | ✅ |
| VI. Frontend | componentes `ui/`, tokens; AA; i18n 3 idiomas | ✅ |
| VII. Deploy | sem infra nova; `Frontend__BaseUrl` e `MailerSend__*` já existem nos ambientes | ✅ |

**Pós-design**: sem violações.

## Project Structure

### Documentation (this feature)

```text
specs/010-transactional-emails/
├── spec.md · plan.md · research.md (R1–R13) · data-model.md · quickstart.md
├── contracts/api.md · contracts/frontend-ui.md
├── checklists/requirements.md
└── tasks.md            # /speckit.tasks
```

### Source Code

```text
backend/
├── Viralt.Infra/EmailTemplates/{pt,en,es}/          # _layout.html/.txt + {id}.html/.txt; README.md
├── Viralt.Infra.Interfaces/AppServices/IEmailTemplateService.cs (+ RenderedEmail)
├── Viralt.Infra/AppServices/{EmailTemplateService,MailerSendAppService}.cs
├── Viralt.DTO/Campaign/EntryActionType.cs            # 50, 51; Enabled 49
├── Viralt.DTO/{Auth,Client,Campaign}/…               # emailConfirmed, requests/results novos
├── Viralt.Domain/Models/{User,Client,EmailConfirmationToken,EmailInvite}.cs
├── Viralt.Domain/Services/{EmailNotificationService,EmailConfirmationService,EmailInviteService}.cs
├── Viralt.Domain/Services/{AuthService,EntryCompletionService,WinnerService,CampaignEntryService}.cs
├── Viralt.Domain/Validators/CampaignEntryValidator.cs
├── Viralt.Infra/Repository/{EmailConfirmationTokenRepository,EmailInviteRepository,…}.cs
├── Viralt.Infra/Context/ViraltContext.cs + Migrations/*AddTransactionalEmails*
├── Viralt.GraphQL/Public/PublicQuery.cs               # myParticipant, myInvites
├── Viralt.API/Controllers/{AuthController,PublicController,DevEmailPreviewController}.cs
├── Viralt.Application/Startup.cs                      # policy email, DI
└── Viralt.Tests/**

frontend/src/
├── Services/{entryActionCatalog,entryMethodState,publicService,authService}.ts
├── Contexts/{AuthContext,PublicCampaignContext}.tsx
├── Components/EntryMethodCard/{ConfirmEmailCard,InviteFriendsForm}.tsx
├── Components/EmailConfirmationBanner/ (painel)
├── Pages/{ConfirmParticipantEmailPage,ConfirmAccountEmailPage}/
├── Pages/CampaignBuilderPage/steps/EntryKindFields.tsx
├── public/locales/{pt,en,es}/translation.json
└── test/*

docs/design/email/ (ux-designer) · docs/EMAILS.pt-BR.md + METODOS_DE_PONTUAR.pt-BR.md + README (analyst)
```

**Structure Decision**: mesma estrutura web (backend + frontend) das features anteriores; a pasta de
modelos fica no `Viralt.Infra`, ao lado do serviço que envia.

## Ordem de execução

1. Em paralelo:
   - **`ux-designer`**: D1 (layout e textos dos 8 e-mails, pt/en/es, em `docs/design/email/`) e D2–D4;
   - **`dotnet-developer`**: tipos 50/51, migration, tokens, serviços de confirmação e convite, regras
     de cumprimento, `IEmailTemplateService` com modelos provisórios, `EmailNotificationService`,
     migração dos dois envios existentes, endpoints, GraphQL, rate limit.
2. **Sessão principal**: gate de design.
3. **`dotnet-developer`**: substitui os modelos provisórios pelos do design (pasta final).
4. **`qa-developer`**: testes do backend (incluindo renderização de todos os modelos).
5. **`react-developer`**: catálogo, cartões, páginas, avisos, cadastro com idioma, i18n, testes.
6. **Sessão principal**: Docker com receptor de e-mail falso, quickstart, axe, `validation.md`.
7. **`analyst`**: `docs/EMAILS.pt-BR.md` (modelos, quando cada um sai, como editar),
   `METODOS_DE_PONTUAR.pt-BR.md` (tipos 50 e 51, verificação) e README.

## Complexity Tracking

Sem violações.
