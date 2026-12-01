# Implementation Plan: Métodos de pontuar, novo fluxo de criação e preview da campanha

**Branch**: `005-campaign-entry-methods` | **Date**: 2026-12-01 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/005-campaign-entry-methods/spec.md`

## Summary

O participante ganha pontos cumprindo tarefas ("métodos de pontuar"). A feature reaproveita a tabela
`campaign_entries` e o CRUD já existentes e faz quatro coisas:

1. **Corrige o modelo e as regras.** Adiciona `unlock_after_points`, cria o enum `EntryActionType`
   com só `VisitPage` habilitado e corrige `client_entries`, que hoje é 1:1 e impede um 2º
   participante. As regras de cumprimento saem do controller para um serviço de domínio
   transacional: mesma campanha, período, obrigatórias primeiro, desbloqueio e diária por dia do
   fuso da campanha. Entra validação com FluentValidation, e publicar passa a exigir ao menos uma
   tarefa.
2. **Novo construtor em 7 passos.** Básicas → Métodos de pontuar → Prêmios → Login → Aparência →
   Configurações → Revisar. O passo de tarefas traz um catálogo de ações e reordenação acessível.
3. **Preview ao vivo.** Usa o mesmo componente de apresentação da página pública (`CampaignPageView`)
   alimentado pelo estado do formulário.
4. **Página pública e atalho.** A página pública vira mobile-first em coluna única, com cartões de
   tarefa que abrem a URL e mostram os estados. O ícone de olho da lista abre a página pública.

## Technical Context

**Language/Version**: C# / .NET 8 (backend); TypeScript 5 / React 18 (frontend)
**Primary Dependencies**:
- Backend: EF Core 9 + Npgsql, HotChocolate (GraphQL), FluentValidation (novo no projeto, skill
  `dotnet-fluent-validation`).
- Frontend: Vite 6, Tailwind 4, Radix (Modal), i18next, FontAwesome. Nenhuma dependência nova.

**Storage**: PostgreSQL. Duas migrations: `AddUnlockAfterPoints` e `ClientEntriesOneToMany`.
**Testing**: xUnit + Moq + EFCore.InMemory (`Viralt.Tests`, pelo `qa-developer`); Vitest
(`frontend/src/test`); harness axe (puppeteer-core + axe-core) da feature 004.
**Target Platform**: API em container Linux (cluster k8s), SPA em nginx; navegadores móveis
modernos.
**Project Type**: web (backend + frontend).
**Performance Goals**: preview atualiza em ≤ 1 s (SC-003), com estado em memória e sem rede.
`complete-entry` com um único `SaveChanges`.
**Constraints**:
- WCAG 2.1 AA, alvos ≥ 44 px e sem rolagem horizontal a partir de 320 px.
- Textos em pt, en e es.
- O fuso é IANA, resolvido com `TimeZoneInfo`, com fallback `America/Sao_Paulo`.

**Scale/Scope**:
- 1 ação habilitada, com o catálogo de cerca de 49 tipos reservado.
- O construtor (~970 linhas) será dividido em componentes de passo.
- 1 tela pública refeita.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Princípio | Verificação | Status |
|---|---|---|
| I. Skills obrigatórias | `dotnet-architecture` (enum, coluna, migration, serviço `EntryCompletionService`); `react-architecture` (`campaignEntryService` / `CampaignEntryContext` / `useCampaignEntry`); `dotnet-fluent-validation` (apoio) | ✅ |
| II. Regras gerais | sem secrets; commits `fix:` só quando pedido; a sessão principal só edita `specs/` e delega o código | ✅ |
| III. Estrutura | código só em `backend/` e `frontend/`; DTO ↔ type com os mesmos nomes camelCase (`unlockAfterPoints`, `code`) | ✅ |
| IV. Agentes | `ux-designer` (spec do passo de tarefas, do modal de catálogo, do preview e do cartão) → `dotnet-developer` → `qa-developer` → `react-developer`; `analyst` atualiza `docs/` | ✅ |
| V. Backend | EF Core; snake_case; PK `client_entries_pkey` em `client_entry_id`; FKs ClientSetNull; `timestamp without time zone` (UTC); `[Authorize]` mantido no CRUD; endpoint público continua anônimo; lógica no Domain | ✅ |
| VI. Frontend | Tailwind + tokens; Context API (sem state lib); `interface`; arrow functions; casing de pastas; Radix Modal; i18n nos 3 idiomas; WCAG AA (reordenação por botões, `aria-live`, foco do modal) | ✅ |
| VII. Deploy | sem mudança de infraestrutura; migrations aplicadas por `Database:MigrateOnStartup` | ✅ |
| Transição | não amplia legado; remove lógica de domínio do controller (`PublicController.CompleteEntry`) | ✅ |

**Pós-design (Phase 1)**: nenhuma violação. O FluentValidation entra como skill de apoio prevista na
constitution (V. Stack, "Skills de apoio").

## Project Structure

### Documentation (this feature)

```text
specs/005-campaign-entry-methods/
├── spec.md
├── plan.md              # este arquivo
├── research.md          # R1–R14
├── data-model.md        # colunas, enum, estados derivados
├── quickstart.md        # roteiro de validação
├── contracts/
│   ├── entry-methods-api.md   # REST + GraphQL + códigos de recusa
│   └── builder-ui.md          # passos, catálogo, preview, cartão, i18n
├── checklists/requirements.md
└── tasks.md             # /speckit.tasks
```

### Source Code (repository root)

```text
backend/
├── Viralt.DTO/
│   ├── Campaign/CampaignEntryDefinitionInfo.cs      # + UnlockAfterPoints
│   ├── Campaign/EntryActionType.cs                  # novo enum + EntryActionTypes.Enabled
│   └── Campaign/EntryCompletionResult.cs            # sucesso, code, entriesEarned, totalEntries, completedAt, pointsMissing
├── Viralt.Domain/
│   ├── Models/CampaignEntry.cs                      # + UnlockAfterPoints, ClientEntries (coleção)
│   ├── Models/ClientEntry.cs                        # navegação N:1
│   ├── Services/EntryCompletionService.cs           # novo: regras R5–R7
│   ├── Interfaces/Services/IEntryCompletionService.cs
│   ├── Validators/CampaignEntryValidator.cs         # novo (FluentValidation)
│   ├── Services/CampaignEntryService.cs             # usa o validador
│   ├── Services/CampaignService.cs                  # publicar exige tarefa
│   └── Services/DevSeedService.cs                   # tarefas T1/T2/T3 VisitPage
├── Viralt.Infra/
│   ├── Context/ViraltContext.cs                     # mapeamentos
│   ├── Migrations/*_AddUnlockAfterPoints.cs
│   ├── Migrations/*_ClientEntriesOneToMany.cs
│   └── Repository/ClientEntryRepository.cs          # busca por client_entry_id; ListByClient
├── Viralt.GraphQL/Types/CampaignEntryType.cs        # esconde campos internos
├── Viralt.API/Controllers/PublicController.cs       # CompleteEntry delega ao serviço
├── Viralt.Application/Startup.cs                    # DI + validators
└── Viralt.Tests/
    ├── Domain/Services/EntryCompletionServiceTests.cs
    ├── Domain/Validators/CampaignEntryValidatorTests.cs
    └── Domain/Services/CampaignPublishTests.cs

frontend/src/
├── types/entryAction.ts, types/campaignEntry.ts     # definição do catálogo; EntryMethod (admin + público)
├── Services/entryActionCatalog.ts                   # catálogo estático
├── Services/campaignEntryService.ts                 # CRUD admin (react-architecture)
├── Contexts/CampaignEntryContext.tsx, hooks/useCampaignEntry.ts
├── Services/publicService.ts                        # unlockAfterPoints, daily, mandatory, code
├── Services/campaignService.ts                      # campaignEntries no getById
├── Services/entryMethodState.ts                     # estado derivado (data-model §6), função pura
├── Components/CampaignPageView/                     # corpo apresentacional da página pública
├── Components/EntryMethodCard/                      # estados + abre a URL
├── Components/EntryActionPicker/                    # modal do catálogo
├── Components/CampaignPreview/                      # moldura + modal "Ver preview"
├── Pages/CampaignBuilderPage/                       # index + steps/{Basic,Entries,Prizes,Login,Appearance,Settings,Review}Step.tsx
├── Pages/PublicCampaignPage/index.tsx               # usa CampaignPageView
├── Pages/CampaignSearchPage/index.tsx               # olho → /c/:slug
└── test/entryMethodState.test.ts, campaignPreview.test.tsx
frontend/public/locales/{pt,en,es}/translation.json
docs/design/                                         # spec do ux-designer (entry methods, preview)
```

**Structure Decision**: web app com `backend/` e `frontend/`, como hoje. O construtor é dividido em
um componente por passo, porque o arquivo atual tem cerca de 970 linhas e ganha dois passos e o
preview. O estado continua no `index.tsx` e desce por props.

## Ordem de execução (por agente)

1. `ux-designer` cria `docs/design/entry-methods.md`: passo de tarefas, modal de catálogo, cartão
   com os 6 estados, preview com moldura e modal, página pública em coluna.
2. `dotnet-developer`:
   - enum, coluna e migrations (incluindo a correção 1:N);
   - `EntryCompletionService`;
   - validador;
   - regra de publicação;
   - GraphQL;
   - seed.
3. `qa-developer` escreve os testes do backend listados no quickstart §5.
4. `react-developer`:
   - catálogo, service, context e hook;
   - `CampaignPageView` e `EntryMethodCard`;
   - construtor em 7 passos e preview;
   - olho;
   - i18n;
   - testes Vitest.
5. A sessão principal roda o quickstart e a auditoria axe e registra o resultado em `specs/005-*/`.
6. `analyst` atualiza `docs/` e o README (como funcionam os métodos de pontuar).

## Complexity Tracking

Sem violações da constitution.
