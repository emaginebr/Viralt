# Implementation Plan: Servidor MCP do Viralt com tokens de acesso

**Branch**: `013-mcp-server` | **Date**: 2026-12-09 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `/specs/013-mcp-server/spec.md`

## Summary

Organizadores passam a operar a conta por assistentes de IA via MCP. A API ganha tokens de acesso
pessoais (`vrt_pat_…`, SHA-256 no banco, expiração de até 1 ano, revogáveis, até 10 ativos, aviso por
e-mail 7 dias antes) e um esquema de autenticação que aceita esses tokens com as mesmas claims do JWT.
Um novo projeto `backend/Viralt.Mcp` (container `viralt-mcp`) expõe 42 ferramentas MCP por Streamable
HTTP em `/mcp`; cada ferramenta chama a API repassando o token, então regras, dono, erros e limites são
os mesmos do painel. O painel ganha a página "Tokens de acesso" com criação, lista, revogação e "Como
usar" (Claude Code, Claude Desktop, Cursor/VS Code, genérico).

## Technical Context

**Language/Version**: C# / .NET 8 (API e MCP); TypeScript / React 18 (painel)
**Primary Dependencies**: ASP.NET Core 8, EF Core 9, FluentValidation, HotChocolate (existentes);
`ModelContextProtocol.AspNetCore` (SDK oficial, versão estável com alvo net8.0 — R2); Vite 6, Tailwind 4,
Radix, i18next (existentes)
**Storage**: PostgreSQL — nova tabela `personal_access_tokens`; MCP sem banco
**Testing**: xUnit + Moq (`Viralt.Tests`, novo `Viralt.Mcp.Tests`); Vitest; MCP Inspector + stack Docker
**Target Platform**: containers Linux (Docker local via WSL2; cluster Kubernetes `viralt`)
**Project Type**: web service (API) + serviço MCP + web app
**Performance Goals**: 95% das leituras via MCP em ≤ 2 s (SC-008); custo extra por requisição com token
= 1 consulta por índice único
**Constraints**: MCP sem secrets além do próprio endereço da API; valor do token nunca persistido nem
logado; API/painel independentes do MCP; tudo escopado ao dono do token
**Scale/Scope**: 42 ferramentas, 4 endpoints novos, 1 tabela, 1 página, 1 modelo de e-mail, 1 serviço
em background, 1 container + manifestos k8s

## Constitution Check

| Princípio | Situação |
|---|---|
| I. Skills obrigatórias | `dotnet-architecture` (entidade `PersonalAccessToken`, DTOs, repositório, serviço, migration), `dotnet-auth` (base: claims e `GetUserId` reaproveitados — ver desvio), `react-architecture` (types/service/context/hook), `k8s-deploy` (deployment/service/ingress do MCP), `dotnet-fluent-validation`, `dotnet-test`, `dotnet-mailersend` via `IEmailNotificationService` existente. ✅ |
| II. Regras gerais | Docker só no WSL2; token nunca em Git/log/frontend persistente (valor só na memória do modal); sessão principal só edita `specs/`/`CLAUDE.md`; commits `fix:`. ✅ |
| III. Estrutura | `backend/Viralt.Mcp` e `backend/Viralt.Mcp.Tests` dentro de `backend/`; Dockerfile próprio em `backend/Viralt.Mcp/Dockerfile` (contexto `./backend`); DTOs camelCase compartilhados via `Viralt.DTO`. ✅ |
| IV. Agentes | `ux-designer` (design da tela) → `dotnet-developer` (API + MCP) → `react-developer` (tela) → `qa-developer` (testes) → `devops-engineer` (Dockerfile, compose, k8s, configmap, pipeline) → `analyst` (docs). ✅ |
| V. Backend | Tabela snake_case, PK `pat_id`, FK `ClientSetNull`, timestamps sem fuso; FluentValidation; `[Authorize]` na classe; nunca logar token. **Desvio**: esquema de autenticação adicional (ver Complexity Tracking). ⚠️ justificado |
| VI. Frontend | Tailwind tokens, `Components/ui`, Radix, sonner, i18n pt/en/es, WCAG 2.1 AA, rota em `RequireAuth`. ✅ |
| VII. Deploy | Nova imagem `viralt-mcp` no GHCR; path `/mcp` no Ingress existente (sem DNS novo); configmap `Mcp__PublicUrl` e `ViraltApi__BaseUrl`; sem secret novo; alteração no cluster só com confirmação. A constitution lista as imagens `viralt-api`/`viralt-web` — a terceira imagem deve ser registrada por emenda PATCH via `/speckit.constitution` após o merge. ✅ |

**Gate**: aprovado com 1 desvio justificado. Reavaliado após o design: sem mudanças.

## Project Structure

### Documentation (this feature)

```text
specs/013-mcp-server/
├── plan.md
├── research.md            # R1–R11
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── api-access-tokens.md
│   ├── mcp-tools.md
│   └── frontend-ui.md
├── checklists/requirements.md
└── tasks.md               # /speckit.tasks
```

### Source Code (repository root)

```text
backend/
├── Viralt.DTO/AccessToken/                 # AccessTokenInfo, InsertInfo, CreatedResult, ListResult, McpSettingsInfo
├── Viralt.DTO/Campaign/ModerateSubmissionRequest.cs   # movido do controller (o MCP usa)
├── Viralt.Domain/Models/PersonalAccessToken.cs
├── Viralt.Domain/Services/AccessTokenService.cs        # criar (gera valor + hash), listar, revogar, validar
├── Viralt.Domain/Validators/AccessTokenInsertValidator.cs
├── Viralt.Infra/Context/ (DbSet + Fluent API) + Migrations/<ts>_PersonalAccessTokens.cs
├── Viralt.Infra/Repository/PersonalAccessTokenRepository.cs
├── Viralt.Infra/EmailTemplates/{pt,en,es}/access-token-expiring.{html,txt}
├── Viralt.API/Auth/PersonalAccessTokenHandler.cs       # esquema PersonalAccessToken + policy scheme "Smart"
├── Viralt.API/Auth/InteractiveSessionRequirement.cs    # política InteractiveSession
├── Viralt.API/Controllers/AccessTokenController.cs     # settings, list, insert, revoke
├── Viralt.API/Services/AccessTokenExpiryNoticeService.cs  # BackgroundService (1 h)
├── Viralt.Application/Startup.cs                       # DI, McpSettings (Mcp:PublicUrl)
├── Viralt.Mcp/                                          # NOVO projeto
│   ├── Program.cs              # AddMcpServer().WithHttpTransport(stateless).WithToolsFromAssembly(); MapMcp("/mcp"); /health
│   ├── Auth/BearerPassthrough.cs   # exige "Bearer vrt_pat_", guarda o token no contexto da requisição
│   ├── Limits/                     # rate limit por token, bloqueio por IP
│   ├── Api/ViraltApiClient.cs      # HttpClient tipado (REST + GraphQL), mapeia erros, paginação
│   ├── Api/GraphQLQueries.cs       # consultas fixas por ferramenta
│   ├── Tools/{Account,Campaign,Entry,Field,Prize,Image,Participant,Submission,Winner,Analytics}Tools.cs
│   ├── Catalog/EntryTypesCatalog.cs
│   ├── appsettings.json / appsettings.Docker.json
│   └── Dockerfile
└── Viralt.Mcp.Tests/                                    # NOVO: ferramentas, mapeamento de erros, limites, cobertura de rotas

frontend/src/
├── types/accessToken.ts
├── Services/accessTokenService.ts
├── Contexts/AccessTokenContext.tsx
├── hooks/useAccessToken.ts
├── Pages/AccessTokenPage/ (index.tsx, CreateTokenModal.tsx, TokenList.tsx, McpHowTo.tsx)
├── App.tsx (rota + provider) e menu da conta
└── public/locales/{pt,en,es}/translation.json (access_tokens.*)

docker-compose.yml               # serviço viralt-mcp (5100:8080, ViraltApi__BaseUrl=http://viralt-api:8080)
deploy/k8s/viralt/               # mcp-deployment.yaml, mcp-service.yaml, ingress path /mcp, configmaps
.github/workflows/deploy-prod.yml  # build/push viralt-mcp
docs/MCP.pt-BR.md                # analyst: guia do MCP e lista de ferramentas
docs/design/access-tokens.md     # ux-designer
```

**Structure Decision**: web application (backend + frontend) com um terceiro serviço .NET no mesmo
`backend/` (mesma solução `Viralt.sln`), imagem e deployment próprios.

## Ordem de execução

1. `ux-designer`: `docs/design/access-tokens.md` (+ mockup HTML).
2. `dotnet-developer`: tabela/migration, serviço, validador, controller, handler + política, e-mail,
   serviço de aviso, `Mcp:PublicUrl`; depois o projeto `Viralt.Mcp` com todas as ferramentas.
3. `react-developer`: página de tokens conforme design e contrato.
4. `qa-developer`: `Viralt.Tests` (tokens/handler/política/aviso) e `Viralt.Mcp.Tests`.
5. `devops-engineer`: Dockerfile do MCP, compose, manifestos k8s, configmaps, pipeline.
6. `analyst`: `docs/MCP.pt-BR.md`, README, `docs/EMAILS.pt-BR.md`; CLAUDE.md (sessão principal) com a
   regra FR-026.
7. Validação do quickstart na stack Docker.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|---|---|---|
| Esquema de autenticação adicional (`PersonalAccessToken`) além do JWT da skill `dotnet-auth` | Assistentes de IA precisam de credencial de longa duração, revogável a qualquer momento e criada sem senha; o login continua só JWT e o token gera as mesmas claims (`sub`, `email`, `name`), então `GetUserId()` e a regra de dono não mudam | Usar o próprio JWT (90 dias, não revogável, exige colar o token de sessão); trocar token por JWT curto (revogação atrasada ou consulta ao banco do mesmo jeito, mais código) |
| Terceiro serviço/imagem (`viralt-mcp`) não listado na constitution | Pedido explícito ("projeto e container separado"); isola o MCP sem secrets | MCP dentro da API (contraria o pedido e mistura protocolos no mesmo processo) |
