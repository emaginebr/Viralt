# Implementation Plan: Métodos de pontuar do Instagram

**Branch**: `011-instagram-entry-methods` | **Date**: 2026-12-07 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/011-instagram-entry-methods/spec.md`

## Summary

- **Sete ações de Instagram**: o tipo `2` vira "Seguir perfil" e os tipos novos são:
  - `52` Visitar perfil;
  - `53` Curtir publicação;
  - `54` Comentar em publicação;
  - `55` Marcar amigos;
  - `56` Compartilhar publicação;
  - `57` Publicar post.
- **Catálogo e grupos**: novo grupo `InstagramTypes` e categoria "Instagram" no construtor. O
  catálogo passa a ter 55 ações disponíveis.
- **Frequência coerente**: 2, 53, 54 e 55 entram em `OnceOnlyTypes` (nunca diárias). A migration
  zera `daily` das tarefas tipo 2 antigas.
- **Dados por ação**:
  - perfil ou publicação normalizados em `target_url`;
  - palavra ou hashtags em `entry_label`;
  - mínimo de amigos na coluna nova `min_mentions`;
  - modo de verificação no `require_verification`, que já existia e não era usado.
- **Modo Confiança**: igual aos links de hoje, pelo `complete-entry`.
- **Modo Comprovante**: o `submit-entry` passa a aceitar tarefas de Instagram com o @ do participante
  e um link ou um print. A conclusão fica pendente até o organizador aprovar na moderação que já existe.
- **@ do participante**: `clients.instagram_handle`, único por campanha, reaproveitado e travado
  depois do primeiro aprovado.
- **Contagens**: aprovados, pendentes e recusados por tarefa no `list/{campaignId}` do dono.
- **Sem integração com o Instagram e sem secret novo**: a verificação automática fica para depois
  (Q1: B).

## Technical Context

**Language/Version**: C# / .NET 8 (backend); TypeScript 5 / React 18 (frontend).
**Primary Dependencies**: EF Core 9, FluentValidation, HotChocolate, ASP.NET RateLimiting, AWSSDK.S3
(via `IImageAppService`, já existente); Vite 6, Tailwind 4, Radix, i18next.
**Storage**: PostgreSQL, com a migration `InstagramEntryMethods`:
- `campaign_entries.min_mentions`;
- `clients.instagram_handle`, com o índice único parcial por campanha;
- `daily = false` no tipo 2.

Os prints vão para o bucket S3 real, com ACL privada (feature 009).
**Testing**: xUnit + Moq (normalização de links e @, validador por tipo, `submit-entry`, unicidade do
@, migração, contagens); Vitest (catálogo, formulário, cartões); axe; roteiro da API no Docker.
**Target Platform**: API em container e SPA em nginx no cluster k8s.
**Project Type**: web (backend + frontend).
**Performance Goals**: concluir ou enviar um comprovante em menos de 2 s sem arquivo. As contagens
por tarefa saem de uma consulta agrupada só.
**Constraints**:
- valores do enum nunca reutilizados;
- `entry_value` continua privado;
- o @ do participante não aparece em listas públicas;
- comprovante em imagem sempre privado;
- WCAG 2.1 AA;
- i18n em pt, en e es;
- nenhuma chamada externa nova.

**Scale/Scope**:
- 6 tipos novos e 1 alterado;
- 1 migration com 2 colunas, 1 índice e 1 ajuste de dados;
- 2 endpoints alterados (`submit-entry`, `CampaignEntry/list`) e 1 lista de moderação ampliada;
- no frontend: 1 categoria, 1 formulário por ação, 1 cartão de comprovante e a moderação ampliada.

Sem NEEDS CLARIFICATION: as duas dúvidas da spec foram respondidas (1: B, 2: A), e as decisões
técnicas estão em `research.md` (R1–R12).

## Constitution Check

| Princípio | Como o plano atende | Status |
|---|---|---|
| I. Skills | `dotnet-architecture` (colunas, migration, serviços), `dotnet-fluent-validation` (regras por tipo), `dotnet-graphql` (campos novos e ocultos), `dotnet-test`; `react-architecture` não se aplica (sem entidade nova no frontend) | ✅ |
| II. Regras gerais | sem secrets novos; sessão principal só em `specs/` e `CLAUDE.md`; commits `fix:` só quando pedidos | ✅ |
| III. Estrutura | backend em `backend/`, frontend em `frontend/`, design em `docs/design/` | ✅ |
| IV. Agentes | `ux-designer` (formulário, cartões e moderação) → gate → `dotnet-developer` e `react-developer` → `qa-developer` → `analyst` | ✅ |
| V. Backend: dados e segurança | `snake_case`, colunas nulas, índice único nomeado; prints privados no S3 real via `IImageAppService`; `entry_value` e `instagram_handle` fora das respostas públicas; envio anônimo limitado por IP (`entry-upload`) | ✅ |
| V. Backend: validação | FluentValidation no `CampaignEntryValidator`; recusas com `code` | ✅ |
| VI. Frontend | componentes `ui/`, tokens; AA; i18n 3 idiomas; links externos com `rel=noopener noreferrer` | ✅ |
| VII. Deploy | sem infra nova; migration aplicada na subida (`Database__MigrateOnStartup`) | ✅ |

## Project Structure

### Documentation (this feature)

```text
specs/011-instagram-entry-methods/
├── spec.md · plan.md · research.md (R1–R12) · data-model.md · quickstart.md
├── contracts/api.md · contracts/frontend-ui.md
├── checklists/requirements.md
└── tasks.md            # /speckit.tasks
```

### Source Code

```text
backend/
├── Viralt.DTO/Campaign/EntryActionType.cs              # 52–57, InstagramTypes, OnceOnly, Enabled 55
├── Viralt.DTO/Campaign/{CampaignEntryInfo,CampaignEntryDefinitionInfo,EntryCompletionResult}.cs
├── Viralt.DTO/Client/…                                 # EntrySubmissionInfo (+proofUrl, handle, requirement)
├── Viralt.Domain/Utils/InstagramUrl.cs                 # perfil, publicação, @, host
├── Viralt.Domain/Models/{CampaignEntry,Client}.cs      # MinMentions, InstagramHandle
├── Viralt.Domain/Validators/CampaignEntryValidator.cs
├── Viralt.Domain/Services/{CampaignEntryService,EntryCompletionService,EntrySubmissionService}.cs
├── Viralt.Infra/Context/ViraltContext.cs + Migrations/*InstagramEntryMethods*
├── Viralt.GraphQL/{Types/CampaignEntryType,Public/Types/ClientPublicType,Public/Types/MyParticipantInfo}.cs
├── Viralt.API/Controllers/{PublicController,CampaignEntryController}.cs
└── Viralt.Tests/**

frontend/src/
├── Services/{entryActionCatalog,entryMethodState,instagram,publicService,clientService}.ts
├── Pages/CampaignBuilderPage/steps/{EntryKindFields,EntriesStep,entrySummary}.tsx|ts
├── Components/EntryMethodCard/{index,InstagramProofForm}.tsx
├── Components/… (lista de moderação de envios)
├── public/locales/{pt,en,es}/translation.json
└── test/*

docs/design/ (ux-designer) · docs/METODOS_DE_PONTUAR.pt-BR.md + README (analyst)
```

**Structure Decision**: mesma estrutura web das features anteriores. O mecanismo de comprovante
reaproveita a moderação da feature 009.

## Ordem de execução

1. Em paralelo:
   - **`ux-designer`**: formulário por ação com o seletor de modo e as explicações, cartões de
     Confiança e Comprovante (com estados), itens de Instagram na moderação e contagens na lista de
     tarefas. Entrega em `docs/design/entry-methods.md` e num mockup HTML.
   - **`dotnet-developer`**: enum e conjuntos, `InstagramUrl`, colunas e migration, validador,
     `complete-entry` e `submit-entry`, @ único, lista de moderação, `stats`, GraphQL.
2. **Sessão principal**: gate de design (axe nos mockups).
3. **`qa-developer`**: testes do backend.
4. **`react-developer`**: catálogo, formulário, cartões, moderação, i18n, testes.
5. **Sessão principal**: Docker (S3 real), quickstart, axe, `validation.md`.
6. **`analyst`**: `docs/METODOS_DE_PONTUAR.pt-BR.md` (as 7 ações, os modos e o comprovante), README e
   `CLAUDE.md` (resumo dos tipos).

## Complexity Tracking

Sem violações.
