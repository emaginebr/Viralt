# Implementation Plan: Times, acesso compartilhado às marcas e e-mail confirmado obrigatório

**Branch**: `016-teams` | **Date**: 2026-12-11 | **Spec**: [spec.md](spec.md)
**Input**: Feature specification from `/specs/016-teams/spec.md`

## Summary

Cada usuário passa a ter um time implícito (ele é o dono) com membros convidados por e-mail ou link.
Membros leem todas as marcas do dono e as campanhas delas (sem dados pessoais de participantes); o
dono concede gravação por marca, que libera campanhas, dados pessoais e dados da marca. Toda a
verificação de posse atual (`CampaignOwnership`, repositórios de marca, `AdminQuery`, desempenho)
passa por um `IAccessService` central com níveis leitura/gravação/dados pessoais/dono; a campanha
continua pertencendo ao dono da marca (`created_by_user_id` registra quem criou). Um filtro global
bloqueia contas com e-mail não confirmado em toda a API do painel (e, por consequência, no MCP) e o
frontend leva essas contas a `/account/confirm-email`. MCP ganha 8 ferramentas de time (56).

## Technical Context

**Language/Version**: C# / .NET 8; TypeScript 5 + React 18
**Primary Dependencies**: ASP.NET Core, EF Core 9 (Npgsql), HotChocolate 14.3, ModelContextProtocol.AspNetCore, MailerSend (`IMailerSendAppService`); Vite 6, Tailwind 4, Radix, i18next — nenhuma dependência nova
**Storage**: PostgreSQL — tabelas `team_members`, `brand_write_permissions`, `team_invites`; coluna `campaigns.created_by_user_id` (migration `Teams`)
**Testing**: xUnit + Moq (`Viralt.Tests`, `Viralt.Mcp.Tests`), Vitest
**Target Platform**: cluster Kubernetes (API, MCP, frontend)
**Project Type**: web application + servidor MCP
**Performance Goals**: verificação de acesso ≤ 2 consultas indexadas por requisição; listas sem N+1 (donos legíveis calculados uma vez por requisição)
**Constraints**: sem acesso → 404; leitura sem gravação → 403 com `code`; efeito imediato de permissões (sem cache de permissões; cache só do e-mail confirmado, 30 s, invalidado ao confirmar); tokens de convite só como hash
**Scale/Scope**: até 20 membros por time, 10 marcas por dono; ~40 pontos de verificação de posse reclassificados (matriz em `contracts/access-matrix.md`)

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Princípio | Situação |
|---|---|
| I. Skills obrigatórias | `dotnet-architecture` (entidades, DTOs, repositórios, serviços, DI, migration), `dotnet-auth` (filtro de e-mail confirmado, política interativa no aceite), `dotnet-fluent-validation` (convites/permissões), `dotnet-mailersend` via `IEmailNotificationService` (template `team-invite`), `dotnet-graphql` (escopo admin), `react-architecture` (types/service/context/hook do time), `dotnet-test` via `qa-developer`. ✅ |
| II. Regras gerais | Sem secrets novos; tokens de convite só como hash; sessão principal edita só `specs/`/`CLAUDE.md`; commits `fix:`. ✅ |
| III. Estrutura | `backend/`, `frontend/`, `docs/`, `docs/design/`; DTO ↔ types camelCase. ✅ |
| IV. Agentes | `ux-designer` (`docs/design/teams.md`) → `dotnet-developer` (dados, acesso, API, GraphQL, MCP, e-mail, filtro) → `react-developer` → `qa-developer` → `analyst` → `devops-engineer` (variáveis `Teams__*` opcionais no configmap/compose/.env.example; deploy). ✅ |
| V. Backend | snake_case, PK identity, FKs `ClientSetNull`, UTC; usuário sempre de `User.GetUserId()`; e-mail pelo serviço de templates; rate limit `[EmailRateLimit]`; regra MCP (rotas novas com ferramenta + `ToolRouteMap`). ✅ |
| VI. Frontend | Componentes `ui/`, Context API (`TeamProvider`), i18n pt/en/es, WCAG AA (matriz de permissões com rótulos, modais Radix). ✅ |
| VII. Deploy | Migration por `MigrateOnStartup`; só variáveis opcionais. ✅ |

Sem violações → Complexity Tracking vazio. Re-check pós-design ✅ (respostas 403 com `code` seguem o
padrão de `ForbiddenException`/`ViraltControllerBase`; índice único parcial já usado na feature 014).

## Project Structure

### Documentation (this feature)

```text
specs/016-teams/
├── plan.md
├── research.md          # R1–R10
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── api-team.md
│   ├── access-matrix.md
│   ├── mcp-tools.md
│   └── ui.md
├── checklists/requirements.md
└── tasks.md             # /speckit.tasks
```

### Source Code (repository root)

```text
backend/
├── Viralt.DTO/Team/                     # TeamInfo, TeamMemberInfo, TeamInviteInfo, MembershipInfo, InviteEmailInput, InviteLinkInput, SetPermissionsInput, InvitePreviewInfo, AcceptInviteInput, TeamCodes
├── Viralt.DTO/Access/AccessInfo.cs, OwnerInfo.cs, AccessCodes.cs
├── Viralt.DTO/Settings/TeamSettings.cs
├── Viralt.Domain/Models/TeamMember.cs, BrandWritePermission.cs, TeamInvite.cs; Campaign.CreatedByUserId
├── Viralt.Domain/Services/AccessService.cs (+ IAccessService), TeamService.cs, TeamInviteService.cs
├── Viralt.Domain/Services/CampaignOwnership.cs  # delega ao IAccessService (níveis)
├── Viralt.Domain/Services/*                     # Brand, Campaign, CampaignEntry, Prize, CampaignField, Client, EntryAnswer, EntrySubmission, Submission, Winner, NewsletterExport, CampaignPerformance, CampaignImageRules → nível da matriz
├── Viralt.Infra/Context/ViraltContext.cs, Repository/TeamMemberRepository.cs, BrandWritePermissionRepository.cs, TeamInviteRepository.cs, Migrations/*_Teams.cs
├── Viralt.Infra/EmailTemplates/pt/team-invite.html|.txt (+ EmailTemplateIds, samples)
├── Viralt.API/Controllers/TeamController.cs, TeamInviteController.cs, ImageController.cs (brandId)
├── Viralt.API/Auth/RequireConfirmedEmailFilter.cs, AllowUnconfirmedEmailAttribute.cs
├── Viralt.GraphQL/Admin/AdminQuery.cs          # escopo por donos legíveis; access/owner nas campanhas
├── Viralt.Mcp/Tools/TeamTools.cs, ToolRouteMap.cs, Api/ApiRoutes.cs
└── Viralt.Tests/, Viralt.Mcp.Tests/

frontend/src/
├── types/team.ts, types/access.ts; Services/teamService.ts; Contexts/TeamContext.tsx; hooks/useTeam.ts
├── Pages/TeamPage/, Pages/InviteAcceptPage/, Pages/ConfirmEmailRequiredPage/
├── Components/RequireAuth.tsx (redireciona não confirmados), Header.tsx (PANEL_NAV "Time")
├── Pages/BrandListPage, BrandFormPage, CampaignSearchPage, CampaignDetailPage, CampaignBuilderPage, ParticipantsPage… (ações por `access`, selo do dono, filtro Time, upload com brandId)
└── i18n + src/test/

docs/design/teams.md (ux-designer); docs/TIMES.pt-BR.md (analyst) + MARCAS, MCP, EMAILS, README
```

**Structure Decision**: aplicação existente (backend + frontend + MCP), sem projeto novo.

## Complexity Tracking

Sem violações.
