# Implementation Plan: Métodos de pontuar do nível 3 (fluxo próprio)

**Branch**: `009-level3-entry-methods` | **Date**: 2026-12-06 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/009-level3-entry-methods/spec.md`

## Summary

O catálogo passa de 41 para **47 ações disponíveis**, liberando as 6 do nível 3:

- **Indicar amigos (3):** a indicação (`?ref=`) já é registrada; a tarefa passa a definir os pontos
  e o limite. Crédito automático na inscrição do amigo, uma linha de cumprimento por indicação. O
  ponto fixo sem tarefa é removido (clarificação Q2).
- **Enviar arquivo (5) e Compra manual (16):** endpoint multipart novo, arquivo privado no S3 (ACL
  privada, aberto só por proxy autenticado), moderação pelo `status` de `client_entries` (em análise
  → aprovado/recusado), pontos só na aprovação (clarificação Q1).
- **Pesquisa (46):** definição e respostas em JSON (`jsonb`), com retrato do texto da época.
- **Newsletter (4):** consentimento explícito gravado com o texto aceito e exportação CSV segura.
- **Bônus de fidelidade (47):** elegibilidade por e-mail em N campanhas anteriores do mesmo dono.

## Technical Context

**Language/Version**: C# / .NET 8 (backend); TypeScript 5 / React 18 (frontend).
**Primary Dependencies**: EF Core 9 (Npgsql, `jsonb`), FluentValidation, HotChocolate, AWSSDK.S3,
ASP.NET RateLimiting; Vite 6, Tailwind 4, Radix, i18next, FontAwesome.
**Storage**: PostgreSQL — migration `AddLevel3EntryMethods` (3 colunas em `campaign_entries`, 5 em
`client_entries`, 1 em `referrals`). S3 (bucket `emagine`, prefixo `viralt/submissions/…`, ACL
privada).
**Testing**: xUnit + Moq; Vitest; harness axe do scratchpad; fluxo de API em node.
**Target Platform**: API em container (1 réplica) e SPA em nginx, no cluster k8s.
**Project Type**: web (backend + frontend).
**Performance Goals**: cumprimento em uma ida e volta; upload de 10 MB sem buffer duplo além do
já usado nas imagens; abrir um arquivo na moderação em < 2 s.
**Constraints**: arquivos de participantes nunca públicos; pontos de envio só na aprovação; WCAG 2.1
AA; i18n pt/en/es; valores do enum nunca reutilizados; CSV sem injeção de fórmula.
**Scale/Scope**: 6 ações; 1 migration; 7 endpoints novos (submit-entry, submissions, submission-file,
approve, reject, newsletter) + mudanças em complete-entry, register, answers; 1 policy de rate
limit; 6 cartões, editor de pesquisa e seção de moderação no frontend.

Sem NEEDS CLARIFICATION: as duas dúvidas da spec foram resolvidas com as opções recomendadas e as
decisões técnicas estão em `research.md` (R1–R12).

## Constitution Check

| Princípio | Verificação | Status |
|---|---|---|
| I. Skills | `dotnet-architecture` (migration, DTOs, repositórios, endpoints), `dotnet-fluent-validation` (validador da pesquisa e campos), `dotnet-s3` (upload privado e leitura), `dotnet-graphql` (campos públicos), `dotnet-test`; `react-architecture` não se aplica (sem entidade nova: serviços existentes ganham métodos) | ✅ |
| II. Regras gerais | sem secrets; sessão principal só em `specs/` e `CLAUDE.md`; commits `fix:` só quando pedidos | ✅ |
| III. Estrutura | `backend/`, `frontend/`, `docs/` | ✅ |
| IV. Agentes | `ux-designer` (D1–D4) → gate → `dotnet-developer` e `react-developer` → `qa-developer` → `analyst` | ✅ |
| V. Backend | regras no domínio (`EntryCompletionService`, serviços novos de moderação/newsletter); endpoints filtrados pelo dono; `snake_case`, FKs `ClientSetNull`, timestamps sem fuso; S3 via `IImageAppService` | ✅ |
| V. Integrações — "URLs públicas e permanentes" | arquivos de participantes ficam **privados** (ACL privada + proxy autenticado) | ⚠ desvio justificado (Complexity Tracking) |
| VI. Frontend | componentes `ui/`, Radix, tokens; AA (fieldset/legend, aria-live, alvos 44 px); i18n nos 3 idiomas | ✅ |
| VII. Deploy | sem infra nova; a migration roda na subida (`Database:MigrateOnStartup`) | ✅ |

**Pós-design**: sem violações além do desvio registrado.

## Project Structure

### Documentation (this feature)

```text
specs/009-level3-entry-methods/
├── spec.md · plan.md · research.md (R1–R12) · data-model.md · quickstart.md
├── contracts/api.md            # validador, complete-entry, submit-entry, moderação, newsletter, GraphQL
├── contracts/frontend-ui.md    # D1–D4, catálogo, construtor, cartões, participantes
├── checklists/requirements.md
└── tasks.md                    # /speckit.tasks
```

### Source Code

```text
backend/
├── Viralt.DTO/Campaign/EntryActionType.cs              # Enabled (47), AnswerTypes +46, ModeratedTypes, OnceOnlyTypes
├── Viralt.DTO/Campaign/{CampaignEntryDefinitionInfo,EntryCompletionResult,EntryAnswerInfo}.cs
├── Viralt.DTO/Campaign/{EntrySurveyInfo,EntrySubmissionInfo}.cs        # novos
├── Viralt.Domain/Models/{CampaignEntry,ClientEntry,Referral}.cs
├── Viralt.Domain/Validators/CampaignEntryValidator.cs  # blocos 3, 4, 5, 16, 46, 47
├── Viralt.Domain/Services/EntryCompletionService.cs    # R2, tipos novos, CreditReferral
├── Viralt.Domain/Services/{EntrySubmissionService,NewsletterExportService}.cs  # novos
├── Viralt.Domain/Services/{CampaignEntryService,EntryAnswerService}.cs
├── Viralt.Infra.Interfaces/AppServices/IImageAppService.cs + Infra/AppServices/ImageAppService.cs
├── Viralt.Infra/Repository/{ClientEntryRepository,ClientRepository,ReferralRepository}.cs
├── Viralt.Infra/Context/ViraltContext.cs + Migrations/*AddLevel3EntryMethods*
├── Viralt.GraphQL/Types/CampaignEntryType.cs + Public/PublicQuery.cs (rejectionReason)
├── Viralt.API/Controllers/{PublicController,ClientController}.cs
├── Viralt.Application/Startup.cs                       # policy entry-upload, DI
└── Viralt.Tests/**

frontend/src/
├── Services/{entryActionCatalog,entryMethodValidation,entryMethodState,publicService,clientService,campaignEntryService}.ts
├── types/{entryAction,campaignEntry,client}.ts
├── Pages/CampaignBuilderPage/steps/{EntriesStep,EntryKindFields,SurveyEditor}.tsx
├── Components/EntryMethodCard/{index,ReferralCard,UploadForm,SurveyForm,ConsentForm}.tsx
├── Pages/ParticipantListPage/{index,AnswersModal,SubmissionsPanel}.tsx
├── public/locales/{pt,en,es}/translation.json
└── test/*

docs/design/{components.md,entry-methods.md,mockups/*}   # ux-designer
docs/METODOS_DE_PONTUAR.pt-BR.md, README                  # analyst
```

**Structure Decision**: mesma estrutura web (backend + frontend) das features 005 e 008.

## Ordem de execução

1. Em paralelo:
   - **`ux-designer`**: D1–D4;
   - **`dotnet-developer`**: conjuntos, migration, validador, `EntryCompletionService` (R2 e tipos
     novos), indicação na inscrição, upload privado, moderação, newsletter, respostas da pesquisa,
     GraphQL, rate limit.
2. **Sessão principal**: gate de design.
3. **`qa-developer`**: testes do backend (validador, cumprimento com moderação, indicação com
   limite/bloqueio, pesquisa, newsletter/CSV, fidelidade, upload por assinatura, moderação por dono,
   GraphQL sem campos privados).
4. **`react-developer`**: catálogo e validação, construtor (campos e editor de pesquisa), cartões,
   estados `pending`/`rejected`, moderação e exportação, i18n, testes.
5. **Sessão principal**: Docker, quickstart, axe e `validation.md`.
6. **`analyst`**: `METODOS_DE_PONTUAR.pt-BR.md` (mapa, catálogo, campos, moderação, indicação,
   exportação) e README.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|---|---|---|
| Arquivos de participantes com ACL privada, sem URL pública (constitution V: "URLs públicas e permanentes") | Comprovantes de compra e fotos enviadas podem conter dados pessoais (FR-006, SC-004). A regra da constitution foi escrita para imagens de campanha, que são públicas por natureza | URL pública com chave aleatória: qualquer vazamento do endereço expõe o arquivo para sempre e não há como revogar; o proxy autenticado reaproveita o filtro por dono |
| Colunas `jsonb` (`survey_data`, `answer_data`) | A pesquisa é lida e gravada inteira e a resposta precisa do retrato da pergunta da época | Tabelas de perguntas, opções e respostas: 3 tabelas e mapeamentos sem nenhuma consulta por pergunta que as justifique |
