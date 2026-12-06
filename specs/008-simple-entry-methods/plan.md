# Implementation Plan: Mapeamento das formas de pontuar e liberação das mais simples

**Branch**: `008-simple-entry-methods` | **Date**: 2026-12-06 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/008-simple-entry-methods/spec.md`

## Summary

O catálogo passa de 1 para 41 ações disponíveis.

- **Ações de link (35):** reaproveitam o mecanismo do Visitar página: link obrigatório, honra e
  botão com o texto da plataforma. No código, entram como um conjunto de tipos, sem código novo por
  ação.
- **Ações com resposta (5):** usam colunas que já existem em `campaign_entries`:
  - código secreto: privado, conferido no servidor, com limite de tentativas;
  - pergunta bônus;
  - ação personalizada;
  - carteira;
  - adicionar à agenda: duas colunas novas de data e geração de `.ics` / Google Agenda no cliente.
- **Respostas:** o organizador vê as respostas por participante num modal da lista de
  participantes, via um endpoint REST novo.
- **Mapa:** as 49 ações ficam documentadas em 4 níveis.

## Technical Context

**Language/Version**: C# / .NET 8 (backend); TypeScript 5 / React 18 (frontend).
**Primary Dependencies**:
- Backend: EF Core 9, FluentValidation, HotChocolate, ASP.NET RateLimiting e `IMemoryCache`.
- Frontend: Vite 6, Tailwind 4, Radix, i18next e FontAwesome (marcas).

**Storage**: PostgreSQL. Migration `AddEntryEventDates` (`event_start_at` e `event_end_at` em
`campaign_entries`). As respostas ficam em `client_entries.entry_value`, que já existe.
**Testing**: xUnit + Moq; Vitest; harness axe do scratchpad.
**Target Platform**: API em container e SPA em nginx, no cluster k8s com 1 réplica da API.
**Project Type**: web (backend + frontend).
**Performance Goals**: cumprimento de tarefa com resposta tão rápido quanto o atual (uma ida e
volta).
**Constraints**:
- o código secreto nunca sai pelo canal público;
- força bruta limitada (5 erros → 10 minutos; 30 requisições/minuto por IP);
- WCAG 2.1 AA;
- i18n pt, en e es;
- valores do enum nunca reutilizados.

**Scale/Scope**:
- 40 ações liberadas;
- 1 migration;
- 1 endpoint novo;
- campos novos no `EntriesStep`, cartões novos no `EntryMethodCard` e um modal na lista de
  participantes.

Sem NEEDS CLARIFICATION: as duas dúvidas da spec estão resolvidas e as decisões técnicas estão em
`research.md` (R1–R9).

## Constitution Check

| Princípio | Verificação | Status |
|---|---|---|
| I. Skills | `dotnet-architecture` (migration, DTO, endpoint), `dotnet-fluent-validation` (validador), `dotnet-graphql` (campos públicos), `dotnet-test`; `react-architecture` não se aplica (sem entidade nova: `clientService` ganha um método) | ✅ |
| II. Regras gerais | sem secrets; commits `fix:` só quando pedidos; a sessão principal edita só `specs/` e `CLAUDE.md` | ✅ |
| III. Estrutura | `backend/`, `frontend/` e `docs/` | ✅ |
| IV. Agentes | `ux-designer` (D1–D4) → gate → `dotnet-developer` e `react-developer` → `qa-developer` → `analyst` | ✅ |
| V. Backend | enum com valores fixos; validação com FluentValidation; regras no `EntryCompletionService` (domínio); endpoint filtrado pelo dono (`User.GetUserId()`); `snake_case` | ✅ |
| VI. Frontend | tokens e cores das plataformas já definidos; componentes `ui/` e Radix; i18n nos 3 idiomas; AA | ✅ |
| VII. Deploy | sem infra nova | ✅ |

**Pós-design**: sem violações.

## Project Structure

### Documentation (this feature)

```text
specs/008-simple-entry-methods/
├── spec.md · plan.md · research.md (R1–R9) · data-model.md · quickstart.md
├── contracts/api.md            # validador por tipo, complete-entry, answers, GraphQL
├── contracts/frontend-ui.md    # D1–D4, catálogo, EntriesStep, EntryMethodCard, participantes
├── checklists/requirements.md
└── tasks.md
```

### Source Code

```text
backend/
├── Viralt.DTO/Campaign/EntryActionType.cs            # LinkTypes, AnswerTypes, Enabled (41)
├── Viralt.DTO/Campaign/CampaignEntryDefinitionInfo.cs # EventStartAt/EventEndAt
├── Viralt.DTO/Campaign/EntryAnswerInfo.cs             # novo
├── Viralt.Domain/Models/CampaignEntry.cs              # EventStartAt/EventEndAt
├── Viralt.Domain/Validators/CampaignEntryValidator.cs # blocos por tipo
├── Viralt.Domain/Services/EntryCompletionService.cs   # resposta, código, limite
├── Viralt.Domain/Services/ClientService.cs (ou novo)  # answers por campanha
├── Viralt.Infra/Context/ViraltContext.cs + Migrations/*AddEntryEventDates*
├── Viralt.GraphQL/Types/CampaignEntryType.cs          # campos novos; EntryValue segue ignorado
├── Viralt.API/Controllers/{PublicController,ClientController}.cs
├── Viralt.Application/Startup.cs                      # policy "entry", IMemoryCache
└── Viralt.Tests/**

frontend/src/
├── Services/{entryActionCatalog,entryMethodValidation,entryMethodState,clientService,publicService}.ts
├── Services/calendarLinks.ts                          # novo (.ics e Google)
├── types/{entryAction,campaignEntry,client}.ts
├── Pages/CampaignBuilderPage/steps/EntriesStep.tsx
├── Components/{EntryMethodCard,EntryActionPicker}/…
├── Pages/ParticipantListPage/index.tsx (+ modal de respostas)
├── public/locales/{pt,en,es}/translation.json
└── test/*

docs/design/{components.md,entry-methods.md,mockups/*}   # ux-designer
docs/METODOS_DE_PONTUAR.pt-BR.md, README                  # analyst
```

## Ordem de execução

1. Em paralelo:
   - **`ux-designer`** faz os itens D1–D4;
   - **`dotnet-developer`** faz enum/conjuntos, migration, validador, cumprimento, GraphQL,
     endpoint `answers` e rate limit.
2. **Sessão principal** faz o gate de design.
3. **`qa-developer`** escreve os testes do backend.
4. **`react-developer`** faz:
   - catálogo e validação;
   - `EntriesStep`;
   - `EntryMethodCard` (link, resposta, personalizada, agenda);
   - lista de participantes;
   - i18n;
   - testes.
5. **Sessão principal**: Docker, quickstart, axe e `validation.md`.
6. **`analyst`**: `METODOS_DE_PONTUAR.pt-BR.md` (mapa de níveis, ações novas, respostas) e README.

## Complexity Tracking

Sem violações.
